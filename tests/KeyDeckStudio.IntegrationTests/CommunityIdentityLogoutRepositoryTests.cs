using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityLogoutRepositoryTests
{
    [Fact]
    public async Task LogoutAsyncRevokesSessionAndTokenFamilyAtomically()
    {
        await using var harness = await LogoutHarness.CreateAsync();
        var setup = await harness.SeedAsync(2);

        var result = await harness.Repository.LogoutAsync(
            CreateCommand(setup.SessionId, setup.LoggedOutAt),
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(setup.LoggedOutAt, result.Session.RevokedAt);
        Assert.Equal(TokenFamilyRevocationReason.Logout, result.FamilyRevocation.Reason);
        Assert.Equal(3, await harness.RevisionSumAsync());
        Assert.Equal(3, await harness.RevokedRowCountAsync());
    }

    [Fact]
    public async Task LogoutAsyncIsIdempotentWithoutExtraRevisionChanges()
    {
        await using var harness = await LogoutHarness.CreateAsync();
        var setup = await harness.SeedAsync(2);
        var command = CreateCommand(setup.SessionId, setup.LoggedOutAt);
        await harness.Repository.LogoutAsync(command, TestContext.Current.CancellationToken);

        var result = await harness.Repository.LogoutAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(3, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAsyncReturnsNullForMissingSession()
    {
        await using var harness = await LogoutHarness.CreateAsync();

        var result = await harness.Repository.LogoutAsync(
            CreateCommand(Guid.NewGuid(), DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal(0, await harness.RevisionSumAsync());
    }

    [Fact]
    public async Task LogoutAsyncRejectsTimeBeforeSessionCreationWithoutWrites()
    {
        await using var harness = await LogoutHarness.CreateAsync();
        var setup = await harness.SeedAsync(2);

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await harness.Repository.LogoutAsync(
                CreateCommand(setup.SessionId, setup.CreatedAt.AddSeconds(-1)),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.RevisionSumAsync());
        Assert.Equal(0, await harness.RevokedRowCountAsync());
    }

    [Fact]
    public async Task LogoutAsyncRejectsOversizedFamilyWithoutWrites()
    {
        await using var harness = await LogoutHarness.CreateAsync();
        var setup = await harness.SeedAsync(129);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Repository.LogoutAsync(
                CreateCommand(setup.SessionId, setup.LoggedOutAt),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.RevisionSumAsync());
        Assert.Equal(0, await harness.RevokedRowCountAsync());
    }

    [Fact]
    public async Task LogoutAsyncValidatesBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityLogoutRepository(factory);
        var invalid = CreateCommand(Guid.NewGuid(), DateTimeOffset.UtcNow) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.LogoutAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task LogoutAsyncHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityLogoutRepository(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.LogoutAsync(
                CreateCommand(Guid.NewGuid(), DateTimeOffset.UtcNow),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static LogoutSessionCommand CreateCommand(Guid sessionId, DateTimeOffset loggedOutAt) =>
        new(IdentityContractValidator.CurrentVersion, sessionId, loggedOutAt);

    private sealed record LogoutSetup(
        Guid SessionId,
        DateTimeOffset CreatedAt,
        DateTimeOffset LoggedOutAt);

    private sealed class LogoutHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityLogoutRepository Repository { get; } = new(factory);

        public static async Task<LogoutHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new LogoutHarness(connection, factory);
        }

        public async Task<LogoutSetup> SeedAsync(int tokenCount)
        {
            var createdAt = DateTimeOffset.UtcNow.AddMinutes(-2);
            var accountId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var familyId = Guid.NewGuid();
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion", "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, 0, 0, $created, $created, 0)
                """,
                ("$id", accountId),
                ("$created", createdAt));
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
            for (var index = 0; index < tokenCount; index++)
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
                    ("$hash", $"{new string('B', 40)}{index}"),
                    ("$created", createdAt),
                    ("$expires", createdAt.AddDays(7)));
            }

            return new LogoutSetup(sessionId, createdAt, createdAt.AddMinutes(1));
        }

        public Task<long> RevisionSumAsync() =>
            ScalarAsync(
                """
                SELECT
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

        private async Task<long> ScalarAsync(string commandText)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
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
