using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedSignInCompositionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task VerifiedCallbackReachesAtomicCreateOrLinkAndSignIn()
    {
        var identity = Identity();
        var flow = new CallbackFlow(Verified(identity));
        var repository = new Repository();
        var signIn = new SignInCompletion();
        await using var composition = Composition(flow, repository, signIn);

        await using var result = await composition.CompleteAsync(
            Callback(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(1, flow.Calls);
        Assert.Equal(1, repository.CreateCalls);
        Assert.Equal(identity, repository.Command!.ProposedLink.IdentityKey);
        Assert.Equal(1, signIn.Calls);
    }

    [Theory]
    [InlineData(CommunityGoogleCallbackCompletionStatus.Cancelled)]
    [InlineData(CommunityGoogleCallbackCompletionStatus.Failed)]
    public async Task ClosedCallbackResultsRemainTokenFree(
        CommunityGoogleCallbackCompletionStatus status)
    {
        var repository = new Repository();
        var signIn = new SignInCompletion();
        await using var composition = Composition(
            new CallbackFlow(new(status, null)),
            repository,
            signIn);

        await using var result = await composition.CompleteAsync(
            Callback(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, repository.CreateCalls);
        Assert.Equal(0, signIn.Calls);
    }

    [Fact]
    public async Task MalformedVerifiedResultStopsBeforeRepository()
    {
        var repository = new Repository();
        await using var composition = Composition(
            new CallbackFlow(
                Verified(Identity() with { Subject = string.Empty })),
            repository,
            new SignInCompletion());

        await using var result = await composition.CompleteAsync(
            Callback(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, repository.CreateCalls);
    }

    [Fact]
    public async Task ReplayFailureCannotCreateSecondAccount()
    {
        var flow = new CallbackFlow(Verified(Identity()))
        {
            ReplayFails = true,
        };
        var repository = new Repository();
        await using var composition = Composition(
            flow,
            repository,
            new SignInCompletion());

        await using var first = await composition.CompleteAsync(
            Callback(),
            Now,
            CancellationToken.None);
        await using var replay = await composition.CompleteAsync(
            Callback(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, first.Status);
        Assert.Equal(first.Status, replay.Status);
        Assert.Equal(1, repository.CreateCalls);
    }

    [Fact]
    public async Task DecodedVerifiedCallbackForwardsBorrowedInputs()
    {
        var flow = new CallbackFlow(Verified(Identity()));
        var repository = new Repository();
        using var correlation = Correlation();
        var query = Query();
        await using var composition = Composition(
            flow,
            repository,
            new SignInCompletion());

        await using var result = await composition.CompleteDecodedQueryAsync(
            correlation,
            query,
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Same(correlation, flow.Correlation);
        Assert.Same(query, flow.Parameters);
        Assert.False(correlation.IsDisposed);
        Assert.Equal(1, repository.CreateCalls);
    }

    [Fact]
    public async Task DecodedClosedResultDoesNotReachRepository()
    {
        var repository = new Repository();
        using var correlation = Correlation();
        await using var composition = Composition(
            new CallbackFlow(
                new(
                    CommunityGoogleCallbackCompletionStatus.Failed,
                    null)),
            repository,
            new SignInCompletion());

        await using var result = await composition.CompleteDecodedQueryAsync(
            correlation,
            Query(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, repository.CreateCalls);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task DecodedReplayCannotCreateSecondAccount()
    {
        var flow = new CallbackFlow(Verified(Identity()))
        {
            ReplayFails = true,
        };
        var repository = new Repository();
        using var correlation = Correlation();
        await using var composition = Composition(
            flow,
            repository,
            new SignInCompletion());

        await using var first = await composition.CompleteDecodedQueryAsync(
            correlation,
            Query(),
            Now,
            CancellationToken.None);
        await using var replay = await composition.CompleteDecodedQueryAsync(
            correlation,
            Query(),
            Now,
            CancellationToken.None);

        Assert.Equal(first.Status, replay.Status);
        Assert.Equal(1, repository.CreateCalls);
    }

    [Fact]
    public async Task DecodedFlowFailureIsGenericAndKeepsBorrowedReference()
    {
        using var correlation = Correlation();
        await using var composition = Composition(
            new CallbackFlow(Verified(Identity())) { Throw = true },
            new Repository(),
            new SignInCompletion());

        await using var result = await composition.CompleteDecodedQueryAsync(
            correlation,
            Query(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task DecodedPreCancellationCallsNoFlow()
    {
        var flow = new CallbackFlow(Verified(Identity()));
        using var correlation = Correlation();
        await using var composition = Composition(
            flow,
            new Repository(),
            new SignInCompletion());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await composition.CompleteDecodedQueryAsync(
                correlation,
                Query(),
                Now,
                cancellation.Token));

        Assert.Equal(0, flow.Calls);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task CallbackFailureMapsToGenericFailure()
    {
        var repository = new Repository();
        await using var composition = Composition(
            new CallbackFlow(Verified(Identity())) { Throw = true },
            repository,
            new SignInCompletion());

        await using var result = await composition.CompleteAsync(
            Callback(),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, repository.CreateCalls);
    }

    [Fact]
    public async Task PreCancellationCallsNoDependency()
    {
        var flow = new CallbackFlow(Verified(Identity()));
        var repository = new Repository();
        var signIn = new SignInCompletion();
        await using var composition = Composition(flow, repository, signIn);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await composition.CompleteAsync(
                Callback(),
                Now,
                cancellation.Token));

        Assert.Equal(0, flow.Calls);
        Assert.Equal(0, repository.CreateCalls);
        Assert.Equal(0, signIn.Calls);
    }

    [Fact]
    public async Task DisposalOwnsBothLifetimesExactlyOnce()
    {
        var flow = new CallbackFlow(Verified(Identity()));
        var signIn = new SignInCompletion();
        var composition = Composition(flow, new Repository(), signIn);

        await composition.DisposeAsync();
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.Equal(1, flow.DisposeCalls);
        Assert.Equal(1, signIn.DisposeCalls);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.CompleteAsync(
                Callback(),
                Now,
                CancellationToken.None));
    }

    [Fact]
    public async Task SignInIsDisposedEvenWhenCallbackDisposalFails()
    {
        var flow = new CallbackFlow(Verified(Identity()))
        {
            ThrowOnDispose = true,
        };
        var signIn = new SignInCompletion();
        var composition = Composition(flow, new Repository(), signIn);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await composition.DisposeAsync());

        Assert.True(composition.IsDisposed);
        Assert.Equal(1, signIn.DisposeCalls);
    }

    [Fact]
    public async Task DiagnosticsRedactAllOwnedDependencies()
    {
        await using var composition = Composition(
            new CallbackFlow(Verified(Identity())),
            new Repository(),
            new SignInCompletion());

        var diagnostic = composition.ToString();

        Assert.Contains("CallbackFlow = [REDACTED]", diagnostic);
        Assert.Contains("Repository = [REDACTED]", diagnostic);
        Assert.Contains("SignIn = [REDACTED]", diagnostic);
        Assert.DoesNotContain("subject_123", diagnostic);
    }

    private static CommunityGoogleAuthenticatedSignInComposition Composition(
        ICommunityOwnedGoogleCallbackCompletionFlow flow,
        IIdentityWorkflowRepository repository,
        ICommunityOwnedExternalIdentitySignInCompletion signIn) =>
        new(flow, repository, new MaterialSource(), signIn);

    private static CommunityGoogleCallbackCompletionResult Verified(
        ExternalIdentityKey identity) =>
        new(CommunityGoogleCallbackCompletionStatus.Verified, identity);

    private static ExternalIdentityKey Identity() =>
        new(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://accounts.google.com"),
            "subject_123");

    private static CommunityGoogleAuthorizationCallback Callback() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            new string('A', 43),
            new string('B', 32),
            null);

    private static ProtectedConfigurationSecret Correlation() =>
        ProtectedConfigurationSecret.Create(new byte[43]);

    private static KeyValuePair<string, string?>[] Query() =>
        new[]
        {
            KeyValuePair.Create<string, string?>("state", new string('A', 43)),
            KeyValuePair.Create<string, string?>("code", new string('B', 32)),
        };

    private sealed class CallbackFlow(
        CommunityGoogleCallbackCompletionResult result) :
        ICommunityOwnedGoogleCallbackCompletionFlow
    {
        public int Calls { get; private set; }
        public int DisposeCalls { get; private set; }
        public bool ReplayFails { get; init; }
        public bool Throw { get; init; }
        public bool ThrowOnDispose { get; init; }
        public ProtectedConfigurationSecret? Correlation { get; private set; }
        public IReadOnlyList<KeyValuePair<string, string?>>? Parameters
        {
            get;
            private set;
        }

        public ValueTask<CommunityGoogleCallbackCompletionResult> CompleteAsync(
            CommunityGoogleAuthorizationCallback callback,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (Throw)
            {
                throw new InvalidOperationException("injected callback failure");
            }

            return ValueTask.FromResult(
                ReplayFails && Calls > 1
                    ? new CommunityGoogleCallbackCompletionResult(
                        CommunityGoogleCallbackCompletionStatus.Failed,
                        null)
                    : result);
        }

        public ValueTask<CommunityGoogleCallbackCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            Correlation = callbackCorrelationReference;
            Parameters = parameters;
            return CompleteAsync(Callback(), observedAt, cancellationToken);
        }

        public void Dispose()
        {
            DisposeCalls++;
            if (ThrowOnDispose)
            {
                throw new InvalidOperationException("injected dispose failure");
            }
        }
    }

    private sealed class MaterialSource :
        ICommunityExternalIdentityRegistrationMaterialSource
    {
        public CommunityExternalIdentityRegistrationMaterial Create() =>
            new(Guid.NewGuid(), Guid.NewGuid());
    }

    private sealed class SignInCompletion :
        ICommunityOwnedExternalIdentitySignInCompletion
    {
        public int Calls { get; private set; }
        public int DisposeCalls { get; private set; }

        public ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
            CreateOrLinkIdentityResult result,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(
                AuthenticatedSignInCompletionResult.Failed());
        }

        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Repository : IIdentityWorkflowRepository
    {
        public int CreateCalls { get; private set; }
        public CreateOrLinkIdentityCommand? Command { get; private set; }

        public ValueTask<AccountIdentityLink?> FindIdentityLinkAsync(
            ExternalIdentityKey identityKey,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult<AccountIdentityLink?>(null);

        public ValueTask<CreateOrLinkIdentityResult> CreateOrLinkAsync(
            CreateOrLinkIdentityCommand command,
            CancellationToken cancellationToken)
        {
            CreateCalls++;
            Command = command;
            return ValueTask.FromResult(
                new CreateOrLinkIdentityResult(
                    AccountLinkDecision.Allowed,
                    true,
                    command.ProposedAccount,
                    command.ProposedLink));
        }

        public ValueTask<UserAccount?> GetAccountAsync(
            Guid userAccountId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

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
