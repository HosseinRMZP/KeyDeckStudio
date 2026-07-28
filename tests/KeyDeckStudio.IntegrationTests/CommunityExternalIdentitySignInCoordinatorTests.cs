using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityExternalIdentitySignInCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task NewVerifiedIdentityCreatesExactAccountAndCompletes()
    {
        var repository = new Repository();
        var material = new MaterialSource();
        var completion = new Completion();

        await using var result = await Coordinator(
            repository,
            material,
            completion).CompleteAsync(
                Identity(),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(1, repository.FindCalls);
        Assert.Equal(0, repository.GetAccountCalls);
        Assert.Equal(1, repository.CreateCalls);
        Assert.Equal(1, material.Calls);
        Assert.Equal(1, completion.Calls);
        Assert.Equal(material.AccountId, repository.Command!.ProposedAccount.Id);
        Assert.Equal(
            material.IdentityLinkId,
            repository.Command.ProposedLink.Id);
        Assert.Equal(Now, repository.Command.LinkRequest.RequestedAt);
        Assert.Equal(repository.Result, completion.Result);
        Assert.Equal(Now, completion.AuthenticatedAt);
    }

    [Fact]
    public async Task ExistingIdentityUsesFreshLinkedAccountWithoutNewMaterial()
    {
        var account = Account();
        var identity = Identity();
        var link = Link(account.Id, identity);
        var repository = new Repository
        {
            ExistingLink = link,
            ExistingAccount = account,
            ResultFactory = command => new(
                AccountLinkDecision.AlreadyLinked,
                false,
                account,
                link),
        };
        var material = new MaterialSource();
        var completion = new Completion();

        await using var result = await Coordinator(
            repository,
            material,
            completion).CompleteAsync(
                identity,
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(1, repository.GetAccountCalls);
        Assert.Equal(0, material.Calls);
        Assert.Equal(account, repository.Command!.ProposedAccount);
        Assert.Equal(link.Id, repository.Command.ProposedLink.Id);
        Assert.Equal(link.UserAccountId, repository.Command.ProposedLink.UserAccountId);
        Assert.Equal(Now, repository.Command.ProposedLink.CreatedAt);
        Assert.Equal(1, completion.Calls);
    }

    [Theory]
    [InlineData(AccountLinkDecision.RecentAuthenticationRequired)]
    [InlineData(AccountLinkDecision.LinkedToDifferentAccount)]
    [InlineData(AccountLinkDecision.AccountUnavailable)]
    public async Task RejectedRepositoryOutcomesAreGeneric(
        AccountLinkDecision decision)
    {
        var repository = new Repository
        {
            ResultFactory = _ => new(decision, false, null, null),
        };
        var completion = new Completion();

        await using var result = await Coordinator(
            repository,
            new MaterialSource(),
            completion).CompleteAsync(
                Identity(),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task MissingLinkedAccountStopsBeforeMutation()
    {
        var repository = new Repository
        {
            ExistingLink = Link(Guid.NewGuid(), Identity()),
        };

        await using var result = await Coordinator(
            repository,
            new MaterialSource(),
            new Completion()).CompleteAsync(
                repository.ExistingLink.IdentityKey,
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, repository.CreateCalls);
    }

    [Fact]
    public async Task MalformedAcceptedResultDoesNotReachCompletion()
    {
        var repository = new Repository
        {
            ResultFactory = _ => new(
                AccountLinkDecision.Allowed,
                true,
                null,
                null),
        };
        var completion = new Completion();

        await using var result = await Coordinator(
            repository,
            new MaterialSource(),
            completion).CompleteAsync(
                Identity(),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task InvalidGeneratedMaterialStopsBeforeMutation()
    {
        var repository = new Repository();
        var material = new MaterialSource { AccountId = Guid.Empty };

        await using var result = await Coordinator(
            repository,
            material,
            new Completion()).CompleteAsync(
                Identity(),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, repository.CreateCalls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DependencyFailuresRemainGeneric(int stage)
    {
        var repository = new Repository
        {
            ThrowFind = stage == 0,
            ThrowCreate = stage == 1,
        };
        var completion = new Completion { Throw = stage == 2 };

        await using var result = await Coordinator(
            repository,
            new MaterialSource(),
            completion).CompleteAsync(
                Identity(),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.AccessTokenLength);
    }

    [Fact]
    public async Task PreCancellationCallsNoDependency()
    {
        var repository = new Repository();
        var material = new MaterialSource();
        var completion = new Completion();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await Coordinator(
                repository,
                material,
                completion).CompleteAsync(
                    Identity(),
                    Now,
                    cancellation.Token));

        Assert.Equal(0, repository.FindCalls);
        Assert.Equal(0, material.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task InvalidIdentityAndTimeCallNoDependency()
    {
        var repository = new Repository();
        var material = new MaterialSource();
        var completion = new Completion();
        var coordinator = Coordinator(repository, material, completion);

        await using var invalidIdentity = await coordinator.CompleteAsync(
            Identity() with { Subject = string.Empty },
            Now,
            CancellationToken.None);
        await using var invalidTime = await coordinator.CompleteAsync(
            Identity(),
            Now.ToOffset(TimeSpan.FromHours(1)),
            CancellationToken.None);

        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            invalidIdentity.Status);
        Assert.Equal(invalidIdentity.Status, invalidTime.Status);
        Assert.Equal(0, repository.FindCalls);
    }

    private static CommunityExternalIdentitySignInCoordinator Coordinator(
        IIdentityWorkflowRepository repository,
        ICommunityExternalIdentityRegistrationMaterialSource material,
        ICommunityExternalIdentitySignInCompletion completion) =>
        new(repository, material, completion);

    private static ExternalIdentityKey Identity() =>
        new(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://accounts.google.com"),
            "subject_123");

    private static UserAccount Account() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static AccountIdentityLink Link(
        Guid accountId,
        ExternalIdentityKey identity) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            accountId,
            identity,
            Now.AddDays(-1));

    private sealed class MaterialSource :
        ICommunityExternalIdentityRegistrationMaterialSource
    {
        public Guid AccountId { get; set; } = Guid.NewGuid();
        public Guid IdentityLinkId { get; set; } = Guid.NewGuid();
        public int Calls { get; private set; }

        public CommunityExternalIdentityRegistrationMaterial Create()
        {
            Calls++;
            return new(AccountId, IdentityLinkId);
        }
    }

    private sealed class Completion :
        ICommunityExternalIdentitySignInCompletion
    {
        public int Calls { get; private set; }
        public bool Throw { get; init; }
        public CreateOrLinkIdentityResult? Result { get; private set; }
        public DateTimeOffset? AuthenticatedAt { get; private set; }

        public ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
            CreateOrLinkIdentityResult result,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
        {
            Calls++;
            Result = result;
            AuthenticatedAt = authenticatedAt;
            if (Throw)
            {
                throw new InvalidOperationException("injected failure");
            }

            return ValueTask.FromResult(
                AuthenticatedSignInCompletionResult.Failed());
        }
    }

    private sealed class Repository : IIdentityWorkflowRepository
    {
        public AccountIdentityLink? ExistingLink { get; init; }
        public UserAccount? ExistingAccount { get; init; }
        public bool ThrowFind { get; init; }
        public bool ThrowCreate { get; init; }
        public int FindCalls { get; private set; }
        public int GetAccountCalls { get; private set; }
        public int CreateCalls { get; private set; }
        public CreateOrLinkIdentityCommand? Command { get; private set; }
        public CreateOrLinkIdentityResult? Result { get; private set; }
        public Func<CreateOrLinkIdentityCommand, CreateOrLinkIdentityResult>?
            ResultFactory { get; init; }

        public ValueTask<AccountIdentityLink?> FindIdentityLinkAsync(
            ExternalIdentityKey identityKey,
            CancellationToken cancellationToken)
        {
            FindCalls++;
            if (ThrowFind)
            {
                throw new InvalidOperationException("injected find failure");
            }

            return ValueTask.FromResult(ExistingLink);
        }

        public ValueTask<UserAccount?> GetAccountAsync(
            Guid userAccountId,
            CancellationToken cancellationToken)
        {
            GetAccountCalls++;
            return ValueTask.FromResult(ExistingAccount);
        }

        public ValueTask<CreateOrLinkIdentityResult> CreateOrLinkAsync(
            CreateOrLinkIdentityCommand command,
            CancellationToken cancellationToken)
        {
            CreateCalls++;
            Command = command;
            if (ThrowCreate)
            {
                throw new InvalidOperationException("injected create failure");
            }

            Result =
                ResultFactory?.Invoke(command) ??
                new CreateOrLinkIdentityResult(
                    AccountLinkDecision.Allowed,
                    true,
                    command.ProposedAccount,
                    command.ProposedLink);
            return ValueTask.FromResult(Result);
        }

        public ValueTask<IReadOnlyList<UserSession>> GetSessionsAsync(
            Guid userAccountId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<IReadOnlyList<RefreshTokenRecord>> GetTokenFamilyAsync(
            Guid tokenFamilyId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<AccountUnlinkDecision> UnlinkAsync(
            AccountUnlinkRequest request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<RefreshTokenRotationResult?> RotateRefreshTokenAsync(
            RotateRefreshTokenCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<SessionLogoutResult?> LogoutAsync(
            LogoutSessionCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<LogoutAllResult?> LogoutAllAsync(
            LogoutAllSessionsCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<AuthorizationCodeConsumeResult> TryConsumeAsync(
            AuthorizationCodeRedemption request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask RevokeAsync(
            TokenFamilyRevocation request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
