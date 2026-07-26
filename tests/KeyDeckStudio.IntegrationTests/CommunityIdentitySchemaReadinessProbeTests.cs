using System.Diagnostics;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Community.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentitySchemaReadinessProbeTests
{
    private const string InitialMigrationId = "20260723225422_InitialCommunityIdentity";

    [Fact]
    public async Task ExactAppliedMigrationSetIsCurrent()
    {
        await using var harness = await ProbeHarness.CreateAsync(
            [InitialMigrationId]);

        var result = await CommunityIdentitySchemaReadinessProbe.ReadAsync(
            harness.Factory,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityIdentitySchemaReadinessState.Current, result.State);
        Assert.True(result.RepositoryReady);
        Assert.True(result.MigrationsCurrent);
    }

    [Fact]
    public async Task MissingMigrationIsStaleButRepositoryAnswered()
    {
        await using var harness = await ProbeHarness.CreateAsync([]);

        var result = await CommunityIdentitySchemaReadinessProbe.ReadAsync(
            harness.Factory,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityIdentitySchemaReadinessState.Stale, result.State);
        Assert.True(result.RepositoryReady);
        Assert.False(result.MigrationsCurrent);
    }

    [Fact]
    public async Task UnknownAdditionalMigrationFailsClosedAsStale()
    {
        await using var harness = await ProbeHarness.CreateAsync(
            [InitialMigrationId, "20990101000000_Unknown"]);

        var result = await CommunityIdentitySchemaReadinessProbe.ReadAsync(
            harness.Factory,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityIdentitySchemaReadinessState.Stale, result.State);
    }

    [Fact]
    public async Task ProviderFailureReturnsGenericUnavailable()
    {
        var result = await CommunityIdentitySchemaReadinessProbe.ReadAsync(
            new ThrowingFactory(),
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityIdentitySchemaReadinessState.Unavailable, result.State);
        Assert.False(result.RepositoryReady);
        Assert.False(result.MigrationsCurrent);
    }

    [Fact]
    public async Task TimeoutCancelsPendingFactoryAndReturnsUnavailable()
    {
        var factory = new PendingFactory();

        var result = await CommunityIdentitySchemaReadinessProbe.ReadAsync(
            factory,
            TimeSpan.FromMilliseconds(25),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityIdentitySchemaReadinessState.Unavailable, result.State);
        Assert.Equal(1, factory.CallCount);
    }

    [Fact]
    public async Task CallerCancellationPropagatesBeforeFactoryAccess()
    {
        var factory = new PendingFactory();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await CommunityIdentitySchemaReadinessProbe.ReadAsync(
                factory,
                TimeSpan.FromSeconds(1),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(5001)]
    public async Task InvalidTimeoutIsRejected(int milliseconds)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await CommunityIdentitySchemaReadinessProbe.ReadAsync(
                new ThrowingFactory(),
                TimeSpan.FromMilliseconds(milliseconds),
                TestContext.Current.CancellationToken));
    }

    private sealed class ProbeHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public IDbContextFactory<CommunityIdentityDbContext> Factory { get; } = factory;

        public static async Task<ProbeHarness> CreateAsync(
            IReadOnlyList<string> appliedMigrations)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var create = connection.CreateCommand();
            create.CommandText = """
                CREATE TABLE "__EFMigrationsHistory" (
                    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                    "ProductVersion" TEXT NOT NULL
                );
                """;
            await create.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            foreach (var migration in appliedMigrations)
            {
                await using var insert = connection.CreateCommand();
                insert.CommandText = """
                    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                    VALUES ($migration, '10.0.10');
                    """;
                insert.Parameters.AddWithValue("$migration", migration);
                await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }

            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            return new ProbeHarness(connection, new TestFactory(options));
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    private sealed class TestFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private sealed class ThrowingFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() =>
            throw new InvalidOperationException("Provider details must remain closed.");
    }

    private sealed class PendingFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int CallCount { get; private set; }

        public CommunityIdentityDbContext CreateDbContext() =>
            throw new InvalidOperationException("Only asynchronous creation is expected.");

        public async Task<CommunityIdentityDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new UnreachableException();
        }
    }
}
