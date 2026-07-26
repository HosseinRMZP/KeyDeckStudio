using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityRealPostgreSqlAcceptanceTests
{
    private const string ConnectionEnvironmentVariable =
        "KEYDECKSTUDIO_POSTGRES_ACCEPTANCE_CONNECTION";
    private const string AcceptanceDatabaseName = "keydeck_acceptance";
    private const string InitialMigrationId = "20260723225422_InitialCommunityIdentity";

    [Fact(Explicit = true)]
    public async Task DisposablePostgreSqlAppliesMigrationAndPreservesAtomicRepositorySemantics()
    {
        var connectionString = ReadRestrictedConnectionString();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));

        await AssertEmptyDatabaseAsync(connectionString, timeout.Token);
        var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var factory = new PostgreSqlAcceptanceDbContextFactory(options);

        await using (var context = factory.CreateDbContext())
        {
            await context.Database.MigrateAsync(timeout.Token);
            Assert.Equal([InitialMigrationId], await context.Database.GetAppliedMigrationsAsync(
                timeout.Token));
            Assert.Empty(await context.Database.GetPendingMigrationsAsync(timeout.Token));
        }

        Assert.Equal(5, await CountIdentityTablesAsync(connectionString, timeout.Token));

        var repository = new CommunityIdentityWorkflowRepository(factory);
        var first = CreateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new Uri("https://acceptance-one.example.test"),
            "stable-subject");
        var created = await repository.CreateOrLinkAsync(first, timeout.Token);

        Assert.Equal(AccountLinkDecision.Allowed, created.Decision);
        Assert.True(created.AccountCreated);
        Assert.Equal(first.ProposedAccount, await repository.GetAccountAsync(
            first.ProposedAccount.Id,
            timeout.Token));
        Assert.Equal(first.ProposedLink, await repository.FindIdentityLinkAsync(
            first.ProposedLink.IdentityKey,
            timeout.Token));

        var duplicateLinkId = CreateCommand(
            Guid.NewGuid(),
            first.ProposedLink.Id,
            new Uri("https://acceptance-two.example.test"),
            "other-subject");
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await repository.CreateOrLinkAsync(duplicateLinkId, timeout.Token));
        Assert.Equal(1, await CountRowsAsync(
            connectionString,
            "IdentityUserAccounts",
            timeout.Token));
        Assert.Equal(1, await CountRowsAsync(
            connectionString,
            "IdentityExternalIdentities",
            timeout.Token));

        await AssertConcurrentLinkingIsAtomicAsync(
            factory,
            connectionString,
            timeout.Token);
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
        if (other.Error is null)
        {
            Assert.Equal(AccountLinkDecision.LinkedToDifferentAccount, other.Result!.Decision);
        }
        else
        {
            var postgresError = FindPostgresException(other.Error);
            Assert.NotNull(postgresError);
            Assert.True(
                postgresError.SqlState is PostgresErrorCodes.UniqueViolation
                    or PostgresErrorCodes.SerializationFailure);
        }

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

    private static string ReadRestrictedConnectionString()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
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

    private sealed class PostgreSqlAcceptanceDbContextFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }
}
