using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityWorkflowRepositoryTests
{
    [Fact]
    public async Task ComposedRepositoryImplementsCompletePortAndSharesPersistedState()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseSqlite(connection)
            .Options;
        var factory = new TestDbContextFactory(options);
        await using (var context = factory.CreateDbContext())
        {
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        }

        var repository = new CommunityIdentityWorkflowRepository(factory);
        Assert.IsAssignableFrom<IIdentityWorkflowRepository>(repository);
        var accountId = Guid.NewGuid();
        var first = CreateCommand(accountId, "first", "https://first.example.test");
        var second = CreateCommand(accountId, "second", "https://second.example.test");

        var created = await repository.CreateOrLinkAsync(
            first,
            TestContext.Current.CancellationToken);
        await repository.CreateOrLinkAsync(second, TestContext.Current.CancellationToken);
        var account = await repository.GetAccountAsync(
            accountId,
            TestContext.Current.CancellationToken);
        var linked = await repository.FindIdentityLinkAsync(
            first.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken);
        var unlink = await repository.UnlinkAsync(
            CreateUnlink(accountId, first.ProposedLink.Id),
            TestContext.Current.CancellationToken);
        var removed = await repository.FindIdentityLinkAsync(
            first.ProposedLink.IdentityKey,
            TestContext.Current.CancellationToken);

        Assert.True(created.AccountCreated);
        Assert.Equal(first.ProposedAccount, account);
        Assert.Equal(first.ProposedLink, linked);
        Assert.Equal(AccountUnlinkDecision.Allowed, unlink);
        Assert.Null(removed);
    }

    [Fact]
    public void ConstructorRejectsNullFactory()
    {
        Assert.Throws<ArgumentNullException>(
            () => new CommunityIdentityWorkflowRepository(null!));
    }

    [Fact]
    public async Task ComposedRepositoryPreservesPreCancelledNoContextBehavior()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityWorkflowRepository(factory);
        Assert.IsAssignableFrom<IIdentityWorkflowRepository>(repository);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.GetAccountAsync(
                Guid.NewGuid(),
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

    private static AccountUnlinkRequest CreateUnlink(Guid accountId, Guid linkId)
    {
        var now = DateTimeOffset.UtcNow;
        return new AccountUnlinkRequest(
            IdentityContractValidator.CurrentVersion,
            accountId,
            linkId,
            now.AddMinutes(-1),
            now);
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
