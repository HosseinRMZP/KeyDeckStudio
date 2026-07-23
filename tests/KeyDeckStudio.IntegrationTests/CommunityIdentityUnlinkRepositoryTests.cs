using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityUnlinkRepositoryTests
{
    [Fact]
    public async Task UnlinkAsyncRemovesOneOfTwoOwnedLinksAtomically()
    {
        await using var harness = await UnlinkHarness.CreateAsync();
        var accountId = Guid.NewGuid();
        var first = CreateCommand(accountId, "first", "https://first.example.test");
        var second = CreateCommand(accountId, "second", "https://second.example.test");
        await harness.Writer.CreateOrLinkAsync(first, TestContext.Current.CancellationToken);
        await harness.Writer.CreateOrLinkAsync(second, TestContext.Current.CancellationToken);

        var decision = await harness.Repository.UnlinkAsync(
            CreateRequest(accountId, first.ProposedLink.Id),
            TestContext.Current.CancellationToken);

        Assert.Equal(AccountUnlinkDecision.Allowed, decision);
        Assert.Null(await harness.Reader.FindIdentityLinkAsync(
            first.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken));
        Assert.Equal(second.ProposedLink, await harness.Reader.FindIdentityLinkAsync(
            second.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnlinkAsyncPreservesFinalIdentity()
    {
        await using var harness = await UnlinkHarness.CreateAsync();
        var command = CreateCommand(Guid.NewGuid(), "only", "https://only.example.test");
        await harness.Writer.CreateOrLinkAsync(command, TestContext.Current.CancellationToken);

        var decision = await harness.Repository.UnlinkAsync(
            CreateRequest(command.ProposedAccount.Id, command.ProposedLink.Id),
            TestContext.Current.CancellationToken);

        Assert.Equal(AccountUnlinkDecision.WouldRemoveFinalIdentity, decision);
        Assert.NotNull(await harness.Reader.FindIdentityLinkAsync(
            command.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnlinkAsyncRequiresRecentAuthentication()
    {
        await using var harness = await UnlinkHarness.CreateAsync();
        var accountId = Guid.NewGuid();
        var first = CreateCommand(accountId, "first", "https://first.example.test");
        var second = CreateCommand(accountId, "second", "https://second.example.test");
        await harness.Writer.CreateOrLinkAsync(first, TestContext.Current.CancellationToken);
        await harness.Writer.CreateOrLinkAsync(second, TestContext.Current.CancellationToken);
        var requestedAt = DateTimeOffset.UtcNow;

        var decision = await harness.Repository.UnlinkAsync(
            new AccountUnlinkRequest(
                IdentityContractValidator.CurrentVersion,
                accountId,
                first.ProposedLink.Id,
                requestedAt.AddMinutes(-11),
                requestedAt),
            TestContext.Current.CancellationToken);

        Assert.Equal(AccountUnlinkDecision.RecentAuthenticationRequired, decision);
        Assert.NotNull(await harness.Reader.FindIdentityLinkAsync(
            first.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnlinkAsyncDoesNotRemoveIdentityOwnedByAnotherAccount()
    {
        await using var harness = await UnlinkHarness.CreateAsync();
        var first = CreateCommand(Guid.NewGuid(), "first", "https://first.example.test");
        var second = CreateCommand(Guid.NewGuid(), "second", "https://second.example.test");
        await harness.Writer.CreateOrLinkAsync(first, TestContext.Current.CancellationToken);
        await harness.Writer.CreateOrLinkAsync(second, TestContext.Current.CancellationToken);

        var decision = await harness.Repository.UnlinkAsync(
            CreateRequest(first.ProposedAccount.Id, second.ProposedLink.Id),
            TestContext.Current.CancellationToken);

        Assert.Equal(AccountUnlinkDecision.IdentityNotOwned, decision);
        Assert.NotNull(await harness.Reader.FindIdentityLinkAsync(
            second.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnlinkAsyncReturnsUnavailableForMissingAccount()
    {
        await using var harness = await UnlinkHarness.CreateAsync();

        var decision = await harness.Repository.UnlinkAsync(
            CreateRequest(Guid.NewGuid(), Guid.NewGuid()),
            TestContext.Current.CancellationToken);

        Assert.Equal(AccountUnlinkDecision.AccountUnavailable, decision);
    }

    [Fact]
    public async Task UnlinkAsyncValidatesBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityUnlinkRepository(factory);
        var invalid = CreateRequest(Guid.NewGuid(), Guid.NewGuid()) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.UnlinkAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task UnlinkAsyncHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityUnlinkRepository(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.UnlinkAsync(
                CreateRequest(Guid.NewGuid(), Guid.NewGuid()),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static CreateOrLinkIdentityCommand CreateCommand(
        Guid accountId,
        string subject,
        string issuerText)
    {
        var now = DateTimeOffset.UtcNow;
        var key = new ExternalIdentityKey(
            IdentityContractValidator.CurrentVersion,
            new Uri(issuerText),
            subject);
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

    private static AccountUnlinkRequest CreateRequest(Guid accountId, Guid linkId)
    {
        var now = DateTimeOffset.UtcNow;
        return new AccountUnlinkRequest(
            IdentityContractValidator.CurrentVersion,
            accountId,
            linkId,
            now.AddMinutes(-1),
            now);
    }

    private sealed class UnlinkHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityCreateOrLinkRepository Writer { get; } = new(factory);

        public CommunityIdentityUnlinkRepository Repository { get; } = new(factory);

        public CommunityIdentityRepositoryReader Reader { get; } = new(factory);

        public static async Task<UnlinkHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new UnlinkHarness(connection, factory);
        }

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();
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
