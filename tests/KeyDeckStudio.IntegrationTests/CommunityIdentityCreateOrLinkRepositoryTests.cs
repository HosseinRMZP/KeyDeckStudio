using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityCreateOrLinkRepositoryTests
{
    [Fact]
    public async Task CreateOrLinkAsyncCreatesOneAccountAndLinkAtomically()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var command = CreateCommand(Guid.NewGuid(), Guid.NewGuid());

        var result = await harness.Repository.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        Assert.Equal(AccountLinkDecision.Allowed, result.Decision);
        Assert.True(result.AccountCreated);
        Assert.Equal(command.ProposedAccount, result.Account);
        Assert.Equal(command.ProposedLink, result.Link);
        Assert.Equal(1, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(1, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncRepeatedExactLinkIsIdempotent()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var command = CreateCommand(Guid.NewGuid(), Guid.NewGuid());
        await harness.Repository.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        var result = await harness.Repository.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        Assert.Equal(AccountLinkDecision.AlreadyLinked, result.Decision);
        Assert.False(result.AccountCreated);
        Assert.Equal(command.ProposedAccount, result.Account);
        Assert.Equal(command.ProposedLink, result.Link);
        Assert.Equal(1, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(1, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncDoesNotDiscloseLinkOwnedByAnotherAccount()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var first = CreateCommand(Guid.NewGuid(), Guid.NewGuid());
        await harness.Repository.CreateOrLinkAsync(first, TestContext.Current.CancellationToken);
        var second = CreateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            first.ProposedLink.IdentityKey.Issuer,
            first.ProposedLink.IdentityKey.Subject);

        var result = await harness.Repository.CreateOrLinkAsync(second, TestContext.Current.CancellationToken);

        Assert.Equal(AccountLinkDecision.LinkedToDifferentAccount, result.Decision);
        Assert.Null(result.Account);
        Assert.Null(result.Link);
        Assert.Equal(1, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(1, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncRejectsStaleAuthenticationWithoutWrites()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var now = DateTimeOffset.UtcNow;
        var command = CreateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            authenticatedAt: now.AddMinutes(-11),
            requestedAt: now);

        var result = await harness.Repository.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        Assert.Equal(AccountLinkDecision.RecentAuthenticationRequired, result.Decision);
        Assert.Equal(0, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(0, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncRejectsUnavailableAccountWithoutWrites()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var command = CreateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            status: UserAccountStatus.Suspended);

        var result = await harness.Repository.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        Assert.Equal(AccountLinkDecision.AccountUnavailable, result.Decision);
        Assert.Equal(0, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(0, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncDuplicateLinkIdRollsBackNewAccount()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var sharedLinkId = Guid.NewGuid();
        await harness.Repository.CreateOrLinkAsync(
            CreateCommand(Guid.NewGuid(), sharedLinkId),
            TestContext.Current.CancellationToken);
        var conflicting = CreateCommand(
            Guid.NewGuid(),
            sharedLinkId,
            new Uri("https://other-id.example.test"),
            "another-subject");

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Repository.CreateOrLinkAsync(
                conflicting,
                TestContext.Current.CancellationToken));

        Assert.Equal(1, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(1, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncEnforcesBoundedLinkCountWithoutPartialWrite()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        var accountId = Guid.NewGuid();
        for (var index = 0; index < 16; index++)
        {
            await harness.Repository.CreateOrLinkAsync(
                CreateCommand(
                    accountId,
                    Guid.NewGuid(),
                    new Uri($"https://issuer-{index}.example.test"),
                    $"subject-{index}"),
                TestContext.Current.CancellationToken);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Repository.CreateOrLinkAsync(
                CreateCommand(
                    accountId,
                    Guid.NewGuid(),
                    new Uri("https://issuer-overflow.example.test"),
                    "subject-overflow"),
                TestContext.Current.CancellationToken));

        Assert.Equal(1, await harness.CountAsync("IdentityUserAccounts"));
        Assert.Equal(16, await harness.CountAsync("IdentityExternalIdentities"));
    }

    [Fact]
    public async Task CreateOrLinkAsyncInitializesServerOwnedVersionsToZero()
    {
        await using var harness = await RepositoryHarness.CreateAsync();
        await harness.Repository.CreateOrLinkAsync(
            CreateCommand(Guid.NewGuid(), Guid.NewGuid()),
            TestContext.Current.CancellationToken);

        Assert.Equal(0, await harness.ScalarInt64Async(
            "SELECT \"SecurityVersion\" FROM \"IdentityUserAccounts\""));
        Assert.Equal(0, await harness.ScalarInt64Async(
            "SELECT \"Revision\" FROM \"IdentityUserAccounts\""));
        Assert.Equal(0, await harness.ScalarInt64Async(
            "SELECT \"Revision\" FROM \"IdentityExternalIdentities\""));
    }

    [Fact]
    public async Task CreateOrLinkAsyncValidatesBeforeCreatingAContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityCreateOrLinkRepository(factory);
        var invalid = CreateCommand(Guid.NewGuid(), Guid.NewGuid()) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.CreateOrLinkAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task CreateOrLinkAsyncHonorsPreCancelledRequestBeforeContextCreation()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityCreateOrLinkRepository(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.CreateOrLinkAsync(
                CreateCommand(Guid.NewGuid(), Guid.NewGuid()),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task CreateOrLinkAsyncRetriesTwoPostgreSqlSerializationAborts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (var context = new CommunityIdentityDbContext(options))
        {
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        }

        var factory = new FailingThenAvailableDbContextFactory(
            options,
            PostgresErrorCodes.SerializationFailure,
            failureCount: 2);
        var repository = new CommunityIdentityCreateOrLinkRepository(factory);

        var result = await repository.CreateOrLinkAsync(
            CreateCommand(Guid.NewGuid(), Guid.NewGuid()),
            TestContext.Current.CancellationToken);

        Assert.Equal(AccountLinkDecision.Allowed, result.Decision);
        Assert.Equal(3, factory.CallCount);
    }

    [Fact]
    public async Task CreateOrLinkAsyncStopsAfterThreePostgreSqlSerializationAborts()
    {
        var factory = new AlwaysFailingPostgreSqlDbContextFactory(
            PostgresErrorCodes.SerializationFailure);
        var repository = new CommunityIdentityCreateOrLinkRepository(factory);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await repository.CreateOrLinkAsync(
                CreateCommand(Guid.NewGuid(), Guid.NewGuid()),
                TestContext.Current.CancellationToken));

        Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(3, factory.CallCount);
    }

    [Fact]
    public async Task CreateOrLinkAsyncDoesNotRetryPostgreSqlUniqueViolation()
    {
        var factory = new AlwaysFailingPostgreSqlDbContextFactory(
            PostgresErrorCodes.UniqueViolation);
        var repository = new CommunityIdentityCreateOrLinkRepository(factory);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await repository.CreateOrLinkAsync(
                CreateCommand(Guid.NewGuid(), Guid.NewGuid()),
                TestContext.Current.CancellationToken));

        Assert.Equal(1, factory.CallCount);
    }

    private static CreateOrLinkIdentityCommand CreateCommand(
        Guid accountId,
        Guid linkId,
        Uri? issuer = null,
        string subject = "stable-subject",
        DateTimeOffset? authenticatedAt = null,
        DateTimeOffset? requestedAt = null,
        UserAccountStatus status = UserAccountStatus.Active)
    {
        var requested = requestedAt ?? DateTimeOffset.UtcNow;
        var authenticated = authenticatedAt ?? requested.AddMinutes(-1);
        var key = new ExternalIdentityKey(
            IdentityContractValidator.CurrentVersion,
            issuer ?? new Uri("https://identity.example.test"),
            subject);
        var account = new UserAccount(
            IdentityContractValidator.CurrentVersion,
            accountId,
            status,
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
            authenticated,
            requested);
        return new CreateOrLinkIdentityCommand(
            IdentityContractValidator.CurrentVersion,
            account,
            link,
            request);
    }

    private sealed class RepositoryHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityCreateOrLinkRepository Repository { get; } = new(factory);

        public static async Task<RepositoryHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new RepositoryHarness(connection, factory);
        }

        public async Task<long> CountAsync(string tableName) =>
            await ScalarInt64Async($"SELECT COUNT(*) FROM \"{GetTable(tableName)}\"");

        public async Task<long> ScalarInt64Async(string commandText)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            return Convert.ToInt64(
                await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
                CultureInfo.InvariantCulture);
        }

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();

        private static string GetTable(string tableName) =>
            tableName switch
            {
                "IdentityUserAccounts" => "IdentityUserAccounts",
                "IdentityExternalIdentities" => "IdentityExternalIdentities",
                _ => throw new ArgumentOutOfRangeException(nameof(tableName)),
            };
    }

    private sealed class TestDbContextFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private sealed class RejectingDbContextFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int CallCount { get; private set; }

        public CommunityIdentityDbContext CreateDbContext()
        {
            CallCount++;
            throw new InvalidOperationException("The context must not be created.");
        }
    }

    private sealed class FailingThenAvailableDbContextFactory(
        DbContextOptions<CommunityIdentityDbContext> options,
        string sqlState,
        int failureCount) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int CallCount { get; private set; }

        public CommunityIdentityDbContext CreateDbContext()
        {
            CallCount++;
            if (CallCount <= failureCount)
            {
                throw CreateWrappedPostgreSqlException(sqlState);
            }

            return new CommunityIdentityDbContext(options);
        }
    }

    private sealed class AlwaysFailingPostgreSqlDbContextFactory(string sqlState) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int CallCount { get; private set; }

        public CommunityIdentityDbContext CreateDbContext()
        {
            CallCount++;
            throw CreateWrappedPostgreSqlException(sqlState);
        }
    }

    private static InvalidOperationException CreateWrappedPostgreSqlException(
        string sqlState) =>
        new(
            "Provider operation failed.",
            new PostgresException(
                "PostgreSQL rejected the transaction.",
                "ERROR",
                "ERROR",
                sqlState));
}
