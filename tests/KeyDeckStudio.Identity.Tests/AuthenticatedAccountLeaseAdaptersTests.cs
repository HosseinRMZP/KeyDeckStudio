namespace KeyDeckStudio.Identity.Tests;

public sealed class AuthenticatedAccountLeaseAdaptersTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AcceptedEmailResultRereadsExactActiveAccount()
    {
        var account = Account();
        var reader = new Reader(account);

        await using var lease =
            await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
                EmailResult(account.Id),
                Now,
                reader,
                CancellationToken.None);

        Assert.NotNull(lease);
        Assert.Equal(account, lease.Account);
        Assert.Equal(Now, lease.AuthenticatedAt);
        Assert.Equal(account.Id, reader.RequestedId);
        Assert.Equal(1, reader.Calls);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RejectedEmailResultDoesNotReadAccount(int statusValue)
    {
        var account = Account();
        var reader = new Reader(account);
        var result = EmailResult(account.Id) with
        {
            Status = (EmailSignInStatus)statusValue,
            UserAccountId = null,
            PublicResult = Public(IdentityPublicOutcome.Rejected),
        };

        var lease = await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
            result,
            Now,
            reader,
            CancellationToken.None);

        Assert.Null(lease);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public async Task EmailRereadRequiresExactActiveAccount(
        UserAccountStatus status)
    {
        var expectedId = Guid.NewGuid();
        var reader = new Reader(Account() with
        {
            Id = expectedId,
            Status = status,
        });

        var lease = await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
            EmailResult(expectedId),
            Now,
            reader,
            CancellationToken.None);

        Assert.Null(lease);
        Assert.Equal(1, reader.Calls);
    }

    [Fact]
    public async Task ForeignOrFutureEmailSnapshotFailsGenerically()
    {
        var requestedId = Guid.NewGuid();
        var foreign = new Reader(Account() with { UpdatedAt = Now.AddSeconds(1) });

        var lease = await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
            EmailResult(requestedId),
            Now,
            foreign,
            CancellationToken.None);

        Assert.Null(lease);
    }

    [Fact]
    public async Task EmailReaderFailureClosesAndCancellationPropagates()
    {
        var account = Account();
        var failing = new Reader(account) { Throw = true };
        Assert.Null(await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
            EmailResult(account.Id),
            Now,
            failing,
            CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
                EmailResult(account.Id),
                Now,
                new Reader(account),
                cancellation.Token));
    }

    [Theory]
    [InlineData(AccountLinkDecision.Allowed)]
    [InlineData(AccountLinkDecision.AlreadyLinked)]
    public async Task AcceptedExternalResultUsesExactReturnedSnapshot(
        AccountLinkDecision decision)
    {
        var account = Account();
        var result = ExternalResult(account, decision);

        await using var lease =
            AuthenticatedAccountLeaseAdapters.FromExternalIdentity(result, Now);

        Assert.NotNull(lease);
        Assert.Equal(account, lease.Account);
        Assert.Equal(Now, lease.AuthenticatedAt);
    }

    [Theory]
    [InlineData(AccountLinkDecision.RecentAuthenticationRequired)]
    [InlineData(AccountLinkDecision.LinkedToDifferentAccount)]
    [InlineData(AccountLinkDecision.AccountUnavailable)]
    public void RejectedExternalResultReturnsNoLease(AccountLinkDecision decision)
    {
        Assert.Null(
            AuthenticatedAccountLeaseAdapters.FromExternalIdentity(
                ExternalResult(Account(), decision),
                Now));
    }

    [Fact]
    public void ExternalResultRejectsForeignLinkAndFutureSnapshot()
    {
        var account = Account();
        var foreign = ExternalResult(account, AccountLinkDecision.Allowed) with
        {
            Link = ExternalResult(account, AccountLinkDecision.Allowed).Link! with
            {
                UserAccountId = Guid.NewGuid(),
            },
        };
        var future = ExternalResult(
            account with { UpdatedAt = Now.AddSeconds(1) },
            AccountLinkDecision.AlreadyLinked);

        Assert.Null(
            AuthenticatedAccountLeaseAdapters.FromExternalIdentity(foreign, Now));
        Assert.Null(
            AuthenticatedAccountLeaseAdapters.FromExternalIdentity(future, Now));
    }

    [Fact]
    public async Task LeaseDisposalClearsAccountAndDiagnostics()
    {
        var account = Account();
        var lease = AuthenticatedAccountLeaseAdapters.FromExternalIdentity(
            ExternalResult(account, AccountLinkDecision.Allowed),
            Now);
        Assert.NotNull(lease);
        var text = lease.ToString();

        await lease.DisposeAsync();
        await lease.DisposeAsync();

        Assert.DoesNotContain(account.Id.ToString(), text);
        Assert.Throws<ObjectDisposedException>(() => _ = lease.Account);
    }

    private static EmailSignInResult EmailResult(Guid accountId) =>
        new(
            EmailSignInStatus.Authenticated,
            accountId,
            Public(IdentityPublicOutcome.Accepted));

    private static IdentityPublicResult Public(IdentityPublicOutcome outcome) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            outcome,
            outcome == IdentityPublicOutcome.Accepted
                ? null
                : IdentityPublicErrorCode.AuthenticationFailed);

    private static CreateOrLinkIdentityResult ExternalResult(
        UserAccount account,
        AccountLinkDecision decision)
    {
        var identity = new ExternalIdentityKey(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://accounts.example.test/"),
            "subject_123");
        return new(
            decision,
            decision == AccountLinkDecision.Allowed,
            account,
            new AccountIdentityLink(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                account.Id,
                identity,
                Now));
    }

    private static UserAccount Account() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private sealed class Reader(UserAccount? account) : IEmailSignInAccountReader
    {
        public int Calls { get; private set; }
        public Guid? RequestedId { get; private set; }
        public bool Throw { get; init; }

        public ValueTask<UserAccount?> FindByIdAsync(
            Guid userAccountId,
            CancellationToken cancellationToken)
        {
            Calls++;
            RequestedId = userAccountId;
            cancellationToken.ThrowIfCancellationRequested();
            if (Throw)
            {
                throw new InvalidOperationException("injected failure");
            }

            return ValueTask.FromResult(account);
        }
    }
}
