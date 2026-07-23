using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityRepositoryReaderTests
{
    [Fact]
    public async Task GetAccountAsyncReturnsExactValidatedAccountOrNull()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var command = CreateCommand();
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        var account = await harness.Reader.GetAccountAsync(
            command.ProposedAccount.Id,
            TestContext.Current.CancellationToken);
        var missing = await harness.Reader.GetAccountAsync(
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);

        Assert.Equal(command.ProposedAccount, account);
        Assert.Null(missing);
    }

    [Fact]
    public async Task FindIdentityLinkAsyncUsesExactIssuerAndSubject()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var command = CreateCommand();
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        var link = await harness.Reader.FindIdentityLinkAsync(
            command.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken);
        var missing = await harness.Reader.FindIdentityLinkAsync(
            command.ProposedLink.IdentityKey with { Subject = "different-subject" },
            TestContext.Current.CancellationToken);

        Assert.Equal(command.ProposedLink, link);
        Assert.Null(missing);
    }

    [Fact]
    public async Task GetSessionsAsyncReturnsDeterministicBoundedOrder()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var command = CreateCommand();
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);
        var later = DateTimeOffset.UtcNow;
        var laterId = Guid.NewGuid();
        var earlierId = Guid.NewGuid();
        await harness.InsertSessionAsync(command.ProposedAccount.Id, laterId, Guid.NewGuid(), later);
        await harness.InsertSessionAsync(
            command.ProposedAccount.Id,
            earlierId,
            Guid.NewGuid(),
            later.AddMinutes(-1));

        var sessions = await harness.Reader.GetSessionsAsync(
            command.ProposedAccount.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal([earlierId, laterId], sessions.Select(value => value.Id));
    }

    [Fact]
    public async Task GetSessionsAsyncRejectsPersistedRowsBeyondBound()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var command = CreateCommand();
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);
        var createdAt = DateTimeOffset.UtcNow;
        for (var index = 0; index < 65; index++)
        {
            await harness.InsertSessionAsync(
                command.ProposedAccount.Id,
                Guid.NewGuid(),
                Guid.NewGuid(),
                createdAt.AddSeconds(index));
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Reader.GetSessionsAsync(
                command.ProposedAccount.Id,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetTokenFamilyAsyncReturnsValidatedRecordsInStableOrder()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var command = CreateCommand();
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);
        var familyId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var later = DateTimeOffset.UtcNow;
        await harness.InsertSessionAsync(command.ProposedAccount.Id, sessionId, familyId, later);
        var laterId = Guid.NewGuid();
        var earlierId = Guid.NewGuid();
        await harness.InsertTokenAsync(sessionId, familyId, laterId, later, 'b');
        await harness.InsertTokenAsync(sessionId, familyId, earlierId, later.AddMinutes(-1), 'a');

        var tokens = await harness.Reader.GetTokenFamilyAsync(
            familyId,
            TestContext.Current.CancellationToken);

        Assert.Equal([earlierId, laterId], tokens.Select(value => value.Id));
        Assert.All(tokens, value => Assert.DoesNotContain(value.TokenHash, value.ToString()));
    }

    [Fact]
    public async Task GetTokenFamilyAsyncRejectsPersistedRowsBeyondBound()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var command = CreateCommand();
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);
        var familyId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        await harness.InsertSessionAsync(command.ProposedAccount.Id, sessionId, familyId, createdAt);
        for (var index = 0; index < 65; index++)
        {
            await harness.InsertTokenAsync(
                sessionId,
                familyId,
                Guid.NewGuid(),
                createdAt.AddSeconds(index),
                (char)('a' + (index % 26)),
                index);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Reader.GetTokenFamilyAsync(
                familyId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReaderRejectsInvalidPersistedAccount()
    {
        await using var harness = await ReaderHarness.CreateAsync();
        var accountId = Guid.NewGuid();
        await harness.InsertAccountAsync(accountId, status: 999);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await harness.Reader.GetAccountAsync(
                accountId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReaderValidatesIdentifiersBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var reader = new CommunityIdentityRepositoryReader(factory);

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await reader.GetAccountAsync(
                Guid.Empty,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task ReaderHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var reader = new CommunityIdentityRepositoryReader(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await reader.GetTokenFamilyAsync(Guid.NewGuid(), cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static CreateOrLinkIdentityCommand CreateCommand()
    {
        var now = DateTimeOffset.UtcNow;
        var accountId = Guid.NewGuid();
        var key = new ExternalIdentityKey(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://identity.example.test"),
            "stable-subject");
        return new CreateOrLinkIdentityCommand(
            IdentityContractValidator.CurrentVersion,
            new UserAccount(
                IdentityContractValidator.CurrentVersion,
                accountId,
                UserAccountStatus.Active,
                now.AddMinutes(-2),
                now.AddMinutes(-2)),
            new AccountIdentityLink(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                accountId,
                key,
                now),
            new AccountLinkRequest(
                IdentityContractValidator.CurrentVersion,
                accountId,
                key,
                now.AddMinutes(-1),
                now));
    }

    private sealed class ReaderHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityRepositoryReader Reader { get; } = new(factory);

        public CommunityIdentityCreateOrLinkRepository Writer { get; } = new(factory);

        public static async Task<ReaderHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new ReaderHarness(connection, factory);
        }

        public async Task InsertAccountAsync(Guid accountId, int status)
        {
            var now = DateTimeOffset.UtcNow;
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion", "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, $status, 0, $created, $updated, 0)
                """,
                ("$id", accountId),
                ("$status", status),
                ("$created", now),
                ("$updated", now));
        }

        public async Task InsertSessionAsync(
            Guid accountId,
            Guid sessionId,
            Guid familyId,
            DateTimeOffset createdAt) =>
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
                ("$expires", createdAt.AddDays(1)));

        public async Task InsertTokenAsync(
            Guid sessionId,
            Guid familyId,
            Guid tokenId,
            DateTimeOffset createdAt,
            char hashCharacter,
            int suffix = 0) =>
            await ExecuteAsync(
                """
                INSERT INTO "IdentityRefreshTokens"
                    ("Id", "SchemaVersion", "SessionId", "TokenFamilyId", "TokenHash", "CreatedAt", "ExpiresAt",
                     "RotatedToTokenId", "RevokedAt", "ReuseDetectedAt", "Revision")
                VALUES ($id, 1, $session, $family, $hash, $created, $expires, NULL, NULL, NULL, 0)
                """,
                ("$id", tokenId),
                ("$session", sessionId),
                ("$family", familyId),
                ("$hash", $"{new string(hashCharacter, 32)}-{suffix}"),
                ("$created", createdAt),
                ("$expires", createdAt.AddDays(1)));

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();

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
