using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityRealPostgreSqlAcceptanceTests
{
    private const string LocalConnectionEnvironmentVariable =
        "KEYDECKSTUDIO_POSTGRES_ACCEPTANCE_CONNECTION";
    private const string TlsConnectionEnvironmentVariable =
        "KEYDECKSTUDIO_POSTGRES_TLS_ACCEPTANCE_CONNECTION";
    private const string AcceptanceDatabaseName = "keydeck_acceptance";
    private const string InitialMigrationId = "20260723225422_InitialCommunityIdentity";

    [Fact(Explicit = true)]
    public async Task DisposablePostgreSqlAppliesMigrationAndPreservesAtomicRepositorySemantics()
    {
        var connectionString = ReadRestrictedLocalConnectionString();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));

        await AssertEmptyDatabaseAsync(connectionString, timeout.Token);
        var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var factory = new PostgreSqlAcceptanceDbContextFactory(options);
        await RunAcceptanceAsync(
            factory,
            new CommunityIdentityWorkflowRepository(factory),
            connectionString,
            timeout.Token);
    }

    [Fact(Explicit = true)]
    public async Task ClaimablePostgreSqlPassesHardenedVerifyFullAcceptance()
    {
        var connection = ReadRestrictedTlsConnection();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));

        await AssertEmptyDatabaseAsync(connection.DirectConnectionString, timeout.Token);
        var payloadBytes = Encoding.UTF8.GetBytes(connection.HardenedPayload);
        using var secret = ProtectedConfigurationSecret.Create(payloadBytes);
        CryptographicOperations.ZeroMemory(payloadBytes);
        var intent = new CommunityIdentityPersistenceIntentConfiguration(
            CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
            CommunityIdentityPersistenceProvider.PostgreSql,
            new ProtectedConfigurationReference(
                IdentityContractValidator.CurrentVersion,
                ProtectedConfigurationReferenceKind.DeploymentEnvironment,
                "postgres-tls-acceptance"),
            CommandTimeoutSeconds: 20,
            MaximumPoolSize: 4);
        var build = CommunityPostgreSqlDataSourceFactory.Build(secret, intent);

        Assert.True(build.IsValid);
        Assert.Equal(CommunityPostgreSqlDataSourceBuildFailure.None, build.Failure);
        var handle = Assert.IsType<CommunityPostgreSqlDataSourceHandle>(build.Handle);
        Assert.True(handle.SecurityOptions.VerifyServerCertificateAndHost);
        Assert.False(handle.SecurityOptions.CheckCertificateRevocation);
        await using var composition = CommunityIdentityRepositoryComposition.Create(handle);
        var options = handle.CreateDbContextOptions();
        var factory = new PostgreSqlAcceptanceDbContextFactory(options);

        try
        {
            await RunAcceptanceAsync(
                factory,
                composition.Repository,
                connection.DirectConnectionString,
                timeout.Token);
        }
        finally
        {
            using var cleanupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await ResetPublicSchemaAsync(
                connection.DirectConnectionString,
                cleanupTimeout.Token);
        }

        await AssertEmptyDatabaseAsync(connection.DirectConnectionString, timeout.Token);
    }

    private static async Task RunAcceptanceAsync(
        IDbContextFactory<CommunityIdentityDbContext> factory,
        IIdentityWorkflowRepository repository,
        string connectionString,
        CancellationToken cancellationToken)
    {
        await using (var context = factory.CreateDbContext())
        {
            await context.Database.MigrateAsync(cancellationToken);
            Assert.Equal([InitialMigrationId], await context.Database.GetAppliedMigrationsAsync(
                cancellationToken));
            Assert.Empty(await context.Database.GetPendingMigrationsAsync(cancellationToken));
        }

        Assert.Equal(5, await CountIdentityTablesAsync(connectionString, cancellationToken));

        var first = CreateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Uri("https://acceptance-one.example.test"),
            "stable-subject");
        var created = await repository.CreateOrLinkAsync(first, cancellationToken);

        Assert.Equal(AccountLinkDecision.Allowed, created.Decision);
        Assert.True(created.AccountCreated);
        Assert.Equal(first.ProposedAccount, await repository.GetAccountAsync(
            first.ProposedAccount.Id,
            cancellationToken));
        Assert.Equal(first.ProposedLink, await repository.FindIdentityLinkAsync(
            first.ProposedLink.IdentityKey,
            cancellationToken));

        var duplicateLinkId = CreateCommand(
            Guid.NewGuid(),
            first.ProposedLink.Id,
            new Uri("https://acceptance-two.example.test"),
            "other-subject");
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await repository.CreateOrLinkAsync(
                duplicateLinkId,
                cancellationToken));
        Assert.Equal(1, await CountRowsAsync(
            connectionString,
            "IdentityUserAccounts",
            cancellationToken));
        Assert.Equal(1, await CountRowsAsync(
            connectionString,
            "IdentityExternalIdentities",
            cancellationToken));

        await AssertConcurrentLinkingIsAtomicAsync(
            factory,
            connectionString,
            cancellationToken);
    }

    private static async Task AssertConcurrentLinkingIsAtomicAsync(
        IDbContextFactory<CommunityIdentityDbContext> factory,
        string connectionString,
        CancellationToken cancellationToken)
    {
        var issuer = new Uri("https://acceptance-race.example.test");
        var first = CreateCommand(Guid.NewGuid(), Guid.NewGuid(), issuer, "shared-subject");
        var second = CreateCommand(Guid.NewGuid(), Guid.NewGuid(), issuer, "shared-subject");
        var repository = new CommunityIdentityWorkflowRepository(factory);

        var attempts = await Task.WhenAll(
            CaptureCreateAsync(repository, first, cancellationToken),
            CaptureCreateAsync(repository, second, cancellationToken));

        Assert.Single(attempts, attempt => attempt.Result?.Decision == AccountLinkDecision.Allowed);
        var other = Assert.Single(
            attempts,
            attempt => attempt.Result?.Decision != AccountLinkDecision.Allowed);
        Assert.Null(other.Error);
        Assert.Equal(AccountLinkDecision.LinkedToDifferentAccount, other.Result!.Decision);

        Assert.Equal(1, await CountMatchingAccountsAsync(
            connectionString,
            first.ProposedAccount.Id,
            second.ProposedAccount.Id,
            cancellationToken));
        Assert.Equal(1, await CountMatchingIdentityAsync(
            connectionString,
            issuer.OriginalString,
            "shared-subject",
            cancellationToken));
    }

    private static async Task<CreateAttempt> CaptureCreateAsync(
        CommunityIdentityWorkflowRepository repository,
        CreateOrLinkIdentityCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            return new CreateAttempt(
                await repository.CreateOrLinkAsync(command, cancellationToken),
                null);
        }
        catch (Exception exception) when (IsExpectedConcurrentWriteFailure(exception))
        {
            return new CreateAttempt(null, exception);
        }
    }

    private static bool IsExpectedConcurrentWriteFailure(Exception exception)
    {
        var postgresError = FindPostgresException(exception);
        return postgresError?.SqlState is PostgresErrorCodes.UniqueViolation
            or PostgresErrorCodes.SerializationFailure;
    }

    private static PostgresException? FindPostgresException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is PostgresException postgresException)
            {
                return postgresException;
            }

            exception = exception.InnerException;
        }

        return null;
    }

    private static string ReadRestrictedLocalConnectionString()
    {
        var value = Environment.GetEnvironmentVariable(LocalConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "The explicit disposable PostgreSQL acceptance connection is unavailable.");
        }

        var builder = new NpgsqlConnectionStringBuilder(value);
        if (!string.Equals(builder.Host, "127.0.0.1", StringComparison.Ordinal)
            || !string.Equals(
                builder.Database,
                AcceptanceDatabaseName,
                StringComparison.Ordinal)
            || builder.SslMode != SslMode.Disable)
        {
            throw new InvalidOperationException(
                "The acceptance connection must target the exact local disposable database.");
        }

        builder.Pooling = false;
        builder.Timeout = 5;
        builder.CommandTimeout = 10;
        builder.IncludeErrorDetail = false;
        return builder.ConnectionString;
    }

    private static TlsAcceptanceConnection ReadRestrictedTlsConnection()
    {
        var value = Environment.GetEnvironmentVariable(TlsConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "The explicit TLS PostgreSQL acceptance connection is unavailable.");
        }

        var builder = new NpgsqlConnectionStringBuilder(value);
        var allowedKeys = new HashSet<string>(
            ["Host", "Port", "Database", "Username", "Password"],
            StringComparer.OrdinalIgnoreCase);
        if (!builder.Keys.Cast<string>().All(allowedKeys.Contains)
            || string.IsNullOrWhiteSpace(builder.Host)
            || !builder.Host.EndsWith(".neon.tech", StringComparison.OrdinalIgnoreCase)
            || Uri.CheckHostName(builder.Host) != UriHostNameType.Dns
            || string.IsNullOrWhiteSpace(builder.Database)
            || string.IsNullOrWhiteSpace(builder.Username)
            || string.IsNullOrEmpty(builder.Password))
        {
            throw new InvalidOperationException(
                "The TLS acceptance connection must target an exact Neon DNS endpoint.");
        }

        var hardenedPayload = builder.ConnectionString;
        builder.SslMode = SslMode.VerifyFull;
        builder.CheckCertificateRevocation = false;
        builder.Pooling = false;
        builder.Timeout = 10;
        builder.CommandTimeout = 20;
        builder.IncludeErrorDetail = false;
        return new TlsAcceptanceConnection(hardenedPayload, builder.ConnectionString);
    }

    private static async Task AssertEmptyDatabaseAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        const string commandText = """
            SELECT COUNT(*)
            FROM information_schema.tables
            WHERE table_schema = 'public'
            """;
        Assert.Equal(0, await ExecuteScalarInt64Async(
            connectionString,
            commandText,
            cancellationToken));
    }

    private static async Task<long> CountIdentityTablesAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        const string commandText = """
            SELECT COUNT(*)
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_name LIKE 'Identity%'
            """;
        return await ExecuteScalarInt64Async(
            connectionString,
            commandText,
            cancellationToken);
    }

    private static async Task<long> CountRowsAsync(
        string connectionString,
        string tableName,
        CancellationToken cancellationToken)
    {
        var validatedTable = tableName switch
        {
            "IdentityUserAccounts" => "IdentityUserAccounts",
            "IdentityExternalIdentities" => "IdentityExternalIdentities",
            _ => throw new ArgumentOutOfRangeException(nameof(tableName)),
        };
        return await ExecuteScalarInt64Async(
            connectionString,
            $"SELECT COUNT(*) FROM \"{validatedTable}\"",
            cancellationToken);
    }

    private static async Task<long> CountMatchingAccountsAsync(
        string connectionString,
        Guid firstAccountId,
        Guid secondAccountId,
        CancellationToken cancellationToken)
    {
        const string commandText = """
            SELECT COUNT(*)
            FROM "IdentityUserAccounts"
            WHERE "Id" = @first OR "Id" = @second
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(commandText, connection);
        command.Parameters.AddWithValue("first", firstAccountId);
        command.Parameters.AddWithValue("second", secondAccountId);
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static async Task<long> CountMatchingIdentityAsync(
        string connectionString,
        string issuer,
        string subject,
        CancellationToken cancellationToken)
    {
        const string commandText = """
            SELECT COUNT(*)
            FROM "IdentityExternalIdentities"
            WHERE "Issuer" = @issuer AND "Subject" = @subject
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(commandText, connection);
        command.Parameters.AddWithValue("issuer", issuer);
        command.Parameters.AddWithValue("subject", subject);
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static async Task<long> ExecuteScalarInt64Async(
        string connectionString,
        string commandText,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(commandText, connection);
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static async Task ResetPublicSchemaAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        const string commandText = """
            DROP SCHEMA public CASCADE;
            CREATE SCHEMA public;
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(commandText, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static CreateOrLinkIdentityCommand CreateCommand(
        Guid accountId,
        Guid linkId,
        Uri issuer,
        string subject)
    {
        var requested = DateTimeOffset.FromUnixTimeMilliseconds(
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var key = new ExternalIdentityKey(
            IdentityContractValidator.CurrentVersion,
            issuer,
            subject);
        var account = new UserAccount(
            IdentityContractValidator.CurrentVersion,
            accountId,
            UserAccountStatus.Active,
            requested.AddMinutes(-2),
            requested.AddMinutes(-2));
        var link = new AccountIdentityLink(
            IdentityContractValidator.CurrentVersion,
            linkId,
            accountId,
            key,
            requested);
        var request = new AccountLinkRequest(
            IdentityContractValidator.CurrentVersion,
            accountId,
            key,
            requested.AddMinutes(-1),
            requested);
        return new CreateOrLinkIdentityCommand(
            IdentityContractValidator.CurrentVersion,
            account,
            link,
            request);
    }

    private sealed record CreateAttempt(
        CreateOrLinkIdentityResult? Result,
        Exception? Error);

    private sealed record TlsAcceptanceConnection(
        string HardenedPayload,
        string DirectConnectionString);

    private sealed class PostgreSqlAcceptanceDbContextFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }
}
