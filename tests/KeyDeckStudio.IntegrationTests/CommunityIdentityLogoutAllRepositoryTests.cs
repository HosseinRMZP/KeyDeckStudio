using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityLogoutAllRepositoryTests
{
    [Fact]
    public async Task LogoutAllAsyncRevokesEverySessionAndFamilyAtomically()
    {
        await using var harness = await LogoutAllHarness.CreateAsync();
        var setup = await harness.SeedAsync(sessionCount: 2, tokensPerSession: 2);

        var result = await harness.Repository.LogoutAllAsync(
            CreateCommand(setup.AccountId, setup.LoggedOutAt),
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(1, result.SecurityState.SecurityVersion);
        Assert.Equal(2, result.Sessions.Count);
        Assert.Equal(2, result.FamilyRevocations.Count);
        Assert.Equal(6, await harness.RevokedRowCountAsync());
        Assert.Equal(7, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAllAsyncIncrementsSecurityVersionWithoutSessions()
    {
        await using var harness = await LogoutAllHarness.CreateAsync();
        var setup = await harness.SeedAsync(sessionCount: 0, tokensPerSession: 0);

        var result = await harness.Repository.LogoutAllAsync(
            CreateCommand(setup.AccountId, setup.LoggedOutAt),
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(1, result.SecurityState.SecurityVersion);
        Assert.Empty(result.Sessions);
        Assert.Empty(result.FamilyRevocations);
        Assert.Equal(1, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAllAsyncRepeatedRequestAdvancesOnlyAccountSecurityState()
    {
        await using var harness = await LogoutAllHarness.CreateAsync();
        var setup = await harness.SeedAsync(sessionCount: 1, tokensPerSession: 2);
        var command = CreateCommand(setup.AccountId, setup.LoggedOutAt);
        await harness.Repository.LogoutAllAsync(command, TestContext.Current.CancellationToken);

        var result = await harness.Repository.LogoutAllAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Equal(2, result?.SecurityState.SecurityVersion);
        Assert.Equal(2, await harness.AccountRevisionAsync(setup.AccountId));
        Assert.Equal(5, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAllAsyncReturnsNullForMissingAccount()
    {
        await using var harness = await LogoutAllHarness.CreateAsync();

        var result = await harness.Repository.LogoutAllAsync(
            CreateCommand(Guid.NewGuid(), DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal(0, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAllAsyncRejectsTimeBeforeSecurityStateWithoutWrites()
    {
        await using var harness = await LogoutAllHarness.CreateAsync();
        var setup = await harness.SeedAsync(sessionCount: 1, tokensPerSession: 2);

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await harness.Repository.LogoutAllAsync(
                CreateCommand(setup.AccountId, setup.CreatedAt.AddSeconds(-1)),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.RevisionSumAsync());
        Assert.Equal(0, await harness.RevokedRowCountAsync());
    }

    [Fact]
    public async Task LogoutAllAsyncRejectsSessionSnapshotBeyondBound()
    {
        await using var harness = await LogoutAllHarness.CreateAsync();
        var setup = await harness.SeedAsync(sessionCount: 65, tokensPerSession: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Repository.LogoutAllAsync(
                CreateCommand(setup.AccountId, setup.LoggedOutAt),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAllAsyncValidatesBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityLogoutAllRepository(factory);
        var invalid = CreateCommand(Guid.NewGuid(), DateTimeOffset.UtcNow) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.LogoutAllAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task LogoutAllAsyncHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityLogoutAllRepository(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.LogoutAllAsync(
                CreateCommand(Guid.NewGuid(), DateTimeOffset.UtcNow),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static LogoutAllSessionsCommand CreateCommand(
        Guid accountId,
        DateTimeOffset loggedOutAt) =>
        new(IdentityContractValidator.CurrentVersion, accountId, loggedOutAt);

    private sealed record LogoutAllSetup(
        Guid AccountId,
        DateTimeOffset CreatedAt,
        DateTimeOffset LoggedOutAt);

    private sealed class LogoutAllHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityLogoutAllRepository Repository { get; } = new(factory);

        public static async Task<LogoutAllHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new LogoutAllHarness(connection, factory);
        }

        public async Task<LogoutAllSetup> SeedAsync(
            int sessionCount,
            int tokensPerSession)
        {
            var createdAt = DateTimeOffset.UtcNow.AddMinutes(-2);
            var accountId = Guid.NewGuid();
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion", "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, 0, 0, $created, $created, 0)
                """,
                ("$id", accountId),
                ("$created", createdAt));
            for (var sessionIndex = 0; sessionIndex < sessionCount; sessionIndex++)
            {
                var sessionId = Guid.NewGuid();
                var familyId = Guid.NewGuid();
                await ExecuteAsync(
                    """
                    INSERT INTO "IdentityUserSessions"
                        ("Id", "SchemaVersion", "UserAccountId", "TokenFamilyId", "CreatedAt", "ExpiresAt", "RevokedAt", "Revision")
                    VALUES ($id, 1, $account, $family, $created, $expires, NULL, 0)
                    """,
                    ("$id", sessionId),
                    ("$account", accountId),
                    ("$family", familyId),
                    ("$created", createdAt),
                    ("$expires", createdAt.AddDays(8)));
                for (var tokenIndex = 0; tokenIndex < tokensPerSession; tokenIndex++)
                {
                    await ExecuteAsync(
                        """
                        INSERT INTO "IdentityRefreshTokens"
                            ("Id", "SchemaVersion", "SessionId", "TokenFamilyId", "TokenHash", "CreatedAt", "ExpiresAt",
                             "RotatedToTokenId", "RevokedAt", "ReuseDetectedAt", "Revision")
                        VALUES ($id, 1, $session, $family, $hash, $created, $expires, NULL, NULL, NULL, 0)
                        """,
                        ("$id", Guid.NewGuid()),
                        ("$session", sessionId),
                        ("$family", familyId),
                        ("$hash", $"{new string('C', 36)}{sessionIndex}-{tokenIndex}"),
                        ("$created", createdAt),
                        ("$expires", createdAt.AddDays(7)));
                }
            }

            return new LogoutAllSetup(accountId, createdAt, createdAt.AddMinutes(1));
        }

        public Task<long> AccountRevisionAsync(Guid accountId) =>
            ScalarAsync(
                """SELECT "Revision" FROM "IdentityUserAccounts" WHERE "Id" = $id""",
                ("$id", accountId));

        public Task<long> RevisionSumAsync() =>
            ScalarAsync(
                """
                SELECT
                    COALESCE((SELECT SUM("Revision") FROM "IdentityUserAccounts"), 0) +
                    COALESCE((SELECT SUM("Revision") FROM "IdentityUserSessions"), 0) +
                    COALESCE((SELECT SUM("Revision") FROM "IdentityRefreshTokens"), 0)
                """);

        public Task<long> RevokedRowCountAsync() =>
            ScalarAsync(
                """
                SELECT
                    (SELECT COUNT(*) FROM "IdentityUserSessions" WHERE "RevokedAt" IS NOT NULL) +
                    (SELECT COUNT(*) FROM "IdentityRefreshTokens" WHERE "RevokedAt" IS NOT NULL)
                """);

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();

        private async Task<long> ScalarAsync(
            string commandText,
            params (string Name, object Value)[] parameters)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            foreach (var parameter in parameters)
            {
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            }

            return Convert.ToInt64(
                await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
                CultureInfo.InvariantCulture);
        }

        private async Task ExecuteAsync(
            string commandText,
            params (string Name, object Value)[] parameters)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            foreach (var parameter in parameters)
            {
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            }

            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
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
}
