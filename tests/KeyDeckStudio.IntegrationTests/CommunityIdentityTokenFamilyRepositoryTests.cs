using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityTokenFamilyRepositoryTests
{
    [Fact]
    public async Task RevokeAsyncCommitsSessionAndWholeTokenFamilyAtomically()
    {
        await using var harness = await FamilyHarness.CreateAsync();
        var setup = await harness.SeedAsync(tokenCount: 2);
        var request = CreateRequest(setup.FamilyId, setup.OccurredAt);

        await harness.Repository.RevokeAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, await harness.RevokedSessionCountAsync(setup.FamilyId));
        Assert.Equal(2, await harness.RevokedTokenCountAsync(setup.FamilyId));
        Assert.Equal(1, await harness.SessionRevisionAsync(setup.SessionId));
        Assert.Equal(2, await harness.TokenRevisionSumAsync(setup.FamilyId));
    }

    [Fact]
    public async Task RevokeAsyncIsIdempotentWithoutExtraRevisionChanges()
    {
        await using var harness = await FamilyHarness.CreateAsync();
        var setup = await harness.SeedAsync(tokenCount: 2);
        var request = CreateRequest(setup.FamilyId, setup.OccurredAt);
        await harness.Repository.RevokeAsync(request, TestContext.Current.CancellationToken);

        await harness.Repository.RevokeAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, await harness.SessionRevisionAsync(setup.SessionId));
        Assert.Equal(2, await harness.TokenRevisionSumAsync(setup.FamilyId));
    }

    [Fact]
    public async Task RevokeAsyncTreatsMissingFamilyAsIdempotentNoOp()
    {
        await using var harness = await FamilyHarness.CreateAsync();

        await harness.Repository.RevokeAsync(
            CreateRequest(Guid.NewGuid(), DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Equal(0, await harness.TotalRevisionSumAsync());
    }

    [Fact]
    public async Task RevokeAsyncRejectsEventBeforeTokenCreationWithoutPartialWrites()
    {
        await using var harness = await FamilyHarness.CreateAsync();
        var setup = await harness.SeedAsync(tokenCount: 2);

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await harness.Repository.RevokeAsync(
                CreateRequest(setup.FamilyId, setup.CreatedAt.AddSeconds(-1)),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.TotalRevisionSumAsync());
        Assert.Equal(0, await harness.RevokedTokenCountAsync(setup.FamilyId));
    }

    [Fact]
    public async Task RevokeAsyncRejectsPersistedFamilyBeyondBoundWithoutWrites()
    {
        await using var harness = await FamilyHarness.CreateAsync();
        var setup = await harness.SeedAsync(tokenCount: 129);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Repository.RevokeAsync(
                CreateRequest(setup.FamilyId, setup.OccurredAt),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.TotalRevisionSumAsync());
        Assert.Equal(0, await harness.RevokedTokenCountAsync(setup.FamilyId));
    }

    [Fact]
    public async Task RevokeAsyncValidatesBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityTokenFamilyRepository(factory);
        var invalid = CreateRequest(Guid.NewGuid(), DateTimeOffset.UtcNow) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.RevokeAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task RevokeAsyncHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityTokenFamilyRepository(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.RevokeAsync(
                CreateRequest(Guid.NewGuid(), DateTimeOffset.UtcNow),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static TokenFamilyRevocation CreateRequest(Guid familyId, DateTimeOffset occurredAt) =>
        new(
            IdentityContractValidator.CurrentVersion,
            familyId,
            TokenFamilyRevocationReason.SecurityEvent,
            occurredAt);

    private sealed record FamilySetup(
        Guid SessionId,
        Guid FamilyId,
        DateTimeOffset CreatedAt,
        DateTimeOffset OccurredAt);

    private sealed class FamilyHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityTokenFamilyRepository Repository { get; } = new(factory);

        public static async Task<FamilyHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new FamilyHarness(connection, factory);
        }

        public async Task<FamilySetup> SeedAsync(int tokenCount)
        {
            var createdAt = DateTimeOffset.UtcNow.AddMinutes(-2);
            var occurredAt = createdAt.AddMinutes(1);
            var accountId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var familyId = Guid.NewGuid();
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion", "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, 0, 0, $created, $updated, 0)
                """,
                ("$id", accountId),
                ("$created", createdAt),
                ("$updated", createdAt));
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
                    ("$hash", $"{new string('A', 40)}{index}"),
                    ("$created", createdAt),
                    ("$expires", createdAt.AddDays(7)));
            }

            return new FamilySetup(sessionId, familyId, createdAt, occurredAt);
        }

        public Task<long> RevokedSessionCountAsync(Guid familyId) =>
            ScalarInt64Async(
                """
                SELECT COUNT(*) FROM "IdentityUserSessions"
                WHERE "TokenFamilyId" = $family AND "RevokedAt" IS NOT NULL
                """,
                ("$family", familyId));

        public Task<long> RevokedTokenCountAsync(Guid familyId) =>
            ScalarInt64Async(
                """
                SELECT COUNT(*) FROM "IdentityRefreshTokens"
                WHERE "TokenFamilyId" = $family AND "RevokedAt" IS NOT NULL
                """,
                ("$family", familyId));

        public Task<long> SessionRevisionAsync(Guid sessionId) =>
            ScalarInt64Async(
                """SELECT "Revision" FROM "IdentityUserSessions" WHERE "Id" = $id""",
                ("$id", sessionId));

        public Task<long> TokenRevisionSumAsync(Guid familyId) =>
            ScalarInt64Async(
                """
                SELECT COALESCE(SUM("Revision"), 0) FROM "IdentityRefreshTokens"
                WHERE "TokenFamilyId" = $family
                """,
                ("$family", familyId));

        public Task<long> TotalRevisionSumAsync() =>
            ScalarInt64Async(
                """
                SELECT
                    COALESCE((SELECT SUM("Revision") FROM "IdentityUserSessions"), 0) +
                    COALESCE((SELECT SUM("Revision") FROM "IdentityRefreshTokens"), 0)
                """);

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();

        private async Task<long> ScalarInt64Async(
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
