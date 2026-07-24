using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityAuthorizationCodeRepositoryTests
{
    [Fact]
    public async Task TryConsumeAsyncCommitsExactlyOnceWithOptimisticRevision()
    {
        await using var harness = await CodeHarness.CreateAsync();
        var setup = await harness.SeedAsync();

        var first = await harness.Repository.TryConsumeAsync(
            setup.Request,
            TestContext.Current.CancellationToken);
        var second = await harness.Repository.TryConsumeAsync(
            setup.Request,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthorizationCodeConsumeStatus.Consumed, first.Status);
        Assert.Equal(setup.Request.RedeemedAt, first.ConsumedRecord?.ConsumedAt);
        Assert.Equal(AuthorizationCodeConsumeStatus.AlreadyConsumed, second.Status);
        Assert.Null(second.ConsumedRecord);
        Assert.Equal(1, await harness.RevisionAsync(setup.Record.Id));
        Assert.Equal(setup.Request.RedeemedAt, await harness.ConsumedAtAsync(setup.Record.Id));
    }

    [Fact]
    public async Task TryConsumeAsyncReturnsNotFoundWithoutMutation()
    {
        await using var harness = await CodeHarness.CreateAsync();
        var setup = await harness.SeedAsync();
        var request = setup.Request with { CodeHash = Hash('Z') };

        var result = await harness.Repository.TryConsumeAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthorizationCodeConsumeStatus.NotFound, result.Status);
        Assert.Equal(0, await harness.RevisionAsync(setup.Record.Id));
    }

    [Fact]
    public async Task TryConsumeAsyncRequiresExactRedirect()
    {
        await using var harness = await CodeHarness.CreateAsync();
        var setup = await harness.SeedAsync();
        var request = setup.Request with
        {
            RedirectUri = new Uri("http://127.0.0.1:49153/callback/random-path"),
        };

        var result = await harness.Repository.TryConsumeAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthorizationCodeConsumeStatus.RedirectMismatch, result.Status);
        Assert.Equal(0, await harness.RevisionAsync(setup.Record.Id));
    }

    [Fact]
    public async Task TryConsumeAsyncRequiresExactDerivedPkceChallenge()
    {
        await using var harness = await CodeHarness.CreateAsync();
        var setup = await harness.SeedAsync();
        var request = setup.Request with { DerivedPkceChallenge = Challenge('Y') };

        var result = await harness.Repository.TryConsumeAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthorizationCodeConsumeStatus.PkceMismatch, result.Status);
        Assert.Equal(0, await harness.RevisionAsync(setup.Record.Id));
    }

    [Fact]
    public async Task TryConsumeAsyncRejectsExpiredCodeWithoutMutation()
    {
        await using var harness = await CodeHarness.CreateAsync();
        var setup = await harness.SeedAsync(expired: true);

        var result = await harness.Repository.TryConsumeAsync(
            setup.Request,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthorizationCodeConsumeStatus.Expired, result.Status);
        Assert.Equal(0, await harness.RevisionAsync(setup.Record.Id));
    }

    [Fact]
    public async Task TryConsumeAsyncValidatesBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityAuthorizationCodeRepository(factory);
        var invalid = CreateRequest(DateTimeOffset.UtcNow) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.TryConsumeAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task TryConsumeAsyncHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityAuthorizationCodeRepository(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.TryConsumeAsync(
                CreateRequest(DateTimeOffset.UtcNow),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static AuthorizationCodeRedemption CreateRequest(DateTimeOffset redeemedAt) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Hash('A'),
            new Uri("http://127.0.0.1:49152/callback/random-path"),
            Challenge('X'),
            redeemedAt);

    private static string Hash(char value) => new(value, 48);

    private static string Challenge(char value) => new(value, 43);

    private sealed record CodeSetup(
        AuthorizationCodeRecord Record,
        AuthorizationCodeRedemption Request);

    private sealed class CodeHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityAuthorizationCodeRepository Repository { get; } = new(factory);

        public static async Task<CodeHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new CodeHarness(connection, factory);
        }

        public async Task<CodeSetup> SeedAsync(bool expired = false)
        {
            var now = DateTimeOffset.UtcNow;
            var createdAt = expired ? now.AddMinutes(-10) : now.AddMinutes(-2);
            var expiresAt = expired ? now.AddMinutes(-5) : now.AddMinutes(3);
            var accountId = Guid.NewGuid();
            var record = new AuthorizationCodeRecord(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                accountId,
                Hash('A'),
                new Uri("http://127.0.0.1:49152/callback/random-path"),
                Hash('S'),
                Hash('N'),
                new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    PkceChallengeMethod.S256,
                    Challenge('X')),
                createdAt,
                expiresAt,
                null);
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
                INSERT INTO "IdentityAuthorizationCodes"
                    ("Id", "SchemaVersion", "UserAccountId", "CodeHash", "RedirectUri", "StateHash", "NonceHash",
                     "PkceMethod", "PkceChallenge", "CreatedAt", "ExpiresAt", "ConsumedAt", "Revision")
                VALUES ($id, 1, $account, $code, $redirect, $state, $nonce, 0, $pkce, $created, $expires, NULL, 0)
                """,
                ("$id", record.Id),
                ("$account", accountId),
                ("$code", record.CodeHash),
                ("$redirect", record.RedirectUri.OriginalString),
                ("$state", record.StateHash),
                ("$nonce", record.NonceHash),
                ("$pkce", record.PkceChallenge.Value),
                ("$created", createdAt),
                ("$expires", expiresAt));
            return new CodeSetup(record, CreateRequest(now));
        }

        public async Task<long> RevisionAsync(Guid id) =>
            await ScalarInt64Async(
                """SELECT "Revision" FROM "IdentityAuthorizationCodes" WHERE "Id" = $id""",
                ("$id", id));

        public async Task<DateTimeOffset?> ConsumedAtAsync(Guid id)
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """SELECT "ConsumedAt" FROM "IdentityAuthorizationCodes" WHERE "Id" = $id""";
            command.Parameters.AddWithValue("$id", id);
            var value = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
            return value is null or DBNull
                ? null
                : DateTimeOffset.Parse(
                    Convert.ToString(value, CultureInfo.InvariantCulture)!,
                    CultureInfo.InvariantCulture);
        }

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
