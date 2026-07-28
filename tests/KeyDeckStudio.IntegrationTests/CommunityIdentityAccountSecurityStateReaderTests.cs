using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityAccountSecurityStateReaderTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReturnsExactStateOrNull()
    {
        await using var harness = await Harness.CreateAsync();
        var accountId = Guid.NewGuid();
        await harness.InsertAccountAsync(accountId, securityVersion: 9);

        var state = await harness.Reader.GetAsync(
            accountId,
            TestContext.Current.CancellationToken);
        var missing = await harness.Reader.GetAsync(
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);

        Assert.Equal(new AccountSecurityState(1, accountId, 9, Now), state);
        Assert.Null(missing);
    }

    [Fact]
    public async Task InvalidPersistedSecurityVersionFailsClosed()
    {
        await using var harness = await Harness.CreateAsync();
        var accountId = Guid.NewGuid();
        await harness.InsertAccountAsync(accountId, securityVersion: -1);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await harness.Reader.GetAsync(
                accountId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EmptyIdIsRejectedBeforeContextCreation()
    {
        var factory = new RejectingFactory();
        var reader = new CommunityIdentityAccountSecurityStateReader(factory);

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await reader.GetAsync(
                Guid.Empty,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.Calls);
    }

    [Fact]
    public async Task PreCancellationSkipsContextCreation()
    {
        var factory = new RejectingFactory();
        var reader = new CommunityIdentityAccountSecurityStateReader(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await reader.GetAsync(Guid.NewGuid(), cancellation.Token));

        Assert.Equal(0, factory.Calls);
    }

    private sealed class Harness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) :
        IAsyncDisposable
    {
        public CommunityIdentityAccountSecurityStateReader Reader { get; } = new(factory);

        public static async Task<Harness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new Factory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(
                TestContext.Current.CancellationToken);
            return new Harness(connection, factory);
        }

        public async Task InsertAccountAsync(Guid accountId, long securityVersion)
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion",
                     "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, 0, $security, $created, $updated, 0)
                """;
            command.Parameters.AddWithValue("$id", accountId);
            command.Parameters.AddWithValue("$security", securityVersion);
            command.Parameters.AddWithValue("$created", Now.AddDays(-1));
            command.Parameters.AddWithValue("$updated", Now);
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();
    }

    private sealed class Factory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private sealed class RejectingFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int Calls { get; private set; }

        public CommunityIdentityDbContext CreateDbContext()
        {
            Calls++;
            throw new InvalidOperationException("Context must not be created.");
        }
    }
}
