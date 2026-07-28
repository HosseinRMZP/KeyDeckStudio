namespace KeyDeckStudio.Identity.Tests;

public sealed class AuthenticatedSignInFlowCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AcceptedEmailReadsAccountAndCallsCommonCompletion()
    {
        var account = Account();
        var reader = new Reader(account);
        var service = new TokenService();

        await using var result = await Coordinator(reader, service)
            .CompleteEmailAsync(
                EmailResult(account.Id),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(1, reader.Calls);
        Assert.Equal(1, service.Calls);
        Assert.Equal(account, service.Request!.Account);
        Assert.Equal(Now, service.Request.AuthenticatedAt);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RejectedEmailCallsNoDependency(int statusValue)
    {
        var reader = new Reader(Account());
        var service = new TokenService();
        var signIn = EmailResult(Guid.NewGuid()) with
        {
            Status = (EmailSignInStatus)statusValue,
            UserAccountId = null,
        };

        await using var result = await Coordinator(reader, service)
            .CompleteEmailAsync(signIn, Now, CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, reader.Calls);
        Assert.Equal(0, service.Calls);
    }

    [Fact]
    public async Task EmailReaderFailureCallsNoTokenService()
    {
        var account = Account();
        var reader = new Reader(account) { Throw = true };
        var service = new TokenService();

        await using var result = await Coordinator(reader, service)
            .CompleteEmailAsync(
                EmailResult(account.Id),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(1, reader.Calls);
        Assert.Equal(0, service.Calls);
    }

    [Theory]
    [InlineData(AccountLinkDecision.Allowed)]
    [InlineData(AccountLinkDecision.AlreadyLinked)]
    public async Task AcceptedExternalIdentityCallsCommonCompletion(
        AccountLinkDecision decision)
    {
        var account = Account();
        var service = new TokenService();

        await using var result = await Coordinator(new Reader(null), service)
            .CompleteExternalIdentityAsync(
                ExternalResult(account, decision),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(1, service.Calls);
        Assert.Equal(account, service.Request!.Account);
    }

    [Theory]
    [InlineData(AccountLinkDecision.RecentAuthenticationRequired)]
    [InlineData(AccountLinkDecision.LinkedToDifferentAccount)]
    [InlineData(AccountLinkDecision.AccountUnavailable)]
    public async Task RejectedExternalIdentityCallsNoTokenService(
        AccountLinkDecision decision)
    {
        var service = new TokenService();

        await using var result = await Coordinator(new Reader(null), service)
            .CompleteExternalIdentityAsync(
                ExternalResult(Account(), decision),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, service.Calls);
    }

    [Fact]
    public async Task TokenServiceExceptionMapsIdenticallyForBothFlows()
    {
        var account = Account();
        var service = new TokenService { Throw = true };
        var coordinator = Coordinator(new Reader(account), service);

        await using var email = await coordinator.CompleteEmailAsync(
            EmailResult(account.Id),
            Now,
            CancellationToken.None);
        await using var external =
            await coordinator.CompleteExternalIdentityAsync(
                ExternalResult(account, AccountLinkDecision.AlreadyLinked),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, email.Status);
        Assert.Equal(email.Status, external.Status);
        Assert.Equal(0, email.AccessTokenLength);
        Assert.Equal(0, external.RefreshCredentialLength);
    }

    [Fact]
    public async Task PreCancellationCallsNoDependency()
    {
        var account = Account();
        var reader = new Reader(account);
        var service = new TokenService();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await Coordinator(reader, service).CompleteEmailAsync(
                EmailResult(account.Id),
                Now,
                cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await Coordinator(reader, service)
                .CompleteExternalIdentityAsync(
                    ExternalResult(account, AccountLinkDecision.Allowed),
                    Now,
                    cancellation.Token));

        Assert.Equal(0, reader.Calls);
        Assert.Equal(0, service.Calls);
    }

    private static AuthenticatedSignInFlowCoordinator Coordinator(
        IEmailSignInAccountReader reader,
        IAuthenticatedTokenPairService service) =>
        new(reader, service);

    private static EmailSignInResult EmailResult(Guid accountId) =>
        new(
            EmailSignInStatus.Authenticated,
            accountId,
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                IdentityPublicOutcome.Accepted,
                null));

    private static CreateOrLinkIdentityResult ExternalResult(
        UserAccount account,
        AccountLinkDecision decision) =>
        new(
            decision,
            decision == AccountLinkDecision.Allowed,
            account,
            new AccountIdentityLink(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                account.Id,
                new ExternalIdentityKey(
                    IdentityContractValidator.CurrentVersion,
                    new Uri("https://accounts.example.test/"),
                    "subject_123"),
                Now));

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
        public bool Throw { get; init; }

        public ValueTask<UserAccount?> FindByIdAsync(
            Guid userAccountId,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (Throw)
            {
                throw new InvalidOperationException("injected failure");
            }

            return ValueTask.FromResult(account);
        }
    }

    private sealed class TokenService : IAuthenticatedTokenPairService
    {
        public int Calls { get; private set; }
        public bool Throw { get; init; }
        public AuthenticatedSessionBootstrapRequest? Request { get; private set; }

        public ValueTask<OwnedAuthenticatedTokenPairResult> CreateAsync(
            AuthenticatedSessionBootstrapRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Request = request;
            if (Throw)
            {
                throw new InvalidOperationException("injected failure");
            }

            return ValueTask.FromResult(
                new OwnedAuthenticatedTokenPairResult(
                    new OwnedAuthenticatedSessionBootstrapResult(
                        AuthenticatedSessionBootstrapWriteStatus.Unavailable,
                        null,
                        null,
                        null),
                    null));
        }
    }
}
