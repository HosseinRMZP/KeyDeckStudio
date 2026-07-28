using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owns the complete unregistered authenticated sign-in completion boundary.
/// </summary>
internal sealed class CommunityAuthenticatedSignInComposition :
    ICommunityOwnedExternalIdentitySignInCompletion,
    IAsyncDisposable
{
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private CommunityAuthenticatedTokenServiceComposition? tokenService;
    private AuthenticatedSignInFlowCoordinator? coordinator;

    internal CommunityAuthenticatedSignInComposition(
        IEmailSignInAccountReader emailAccountReader,
        CommunityAuthenticatedTokenServiceComposition tokenService)
    {
        ArgumentNullException.ThrowIfNull(emailAccountReader);
        ArgumentNullException.ThrowIfNull(tokenService);
        ObjectDisposedException.ThrowIf(tokenService.IsDisposed, tokenService);
        this.tokenService = tokenService;
        coordinator = new AuthenticatedSignInFlowCoordinator(
            emailAccountReader,
            tokenService);
    }

    internal bool IsDisposed => Volatile.Read(ref coordinator) is null;

    internal static CommunityAuthenticatedSignInComposition Create(
        CommunityIdentityRepositoryComposition repository,
        CommunityEs256SigningKeyHandle signingKey,
        CommunityRefreshTokenHashKeyHandle refreshHashKey,
        CommunityAccessTokenIssuanceOptions accessTokenOptions,
        ICommunityAccessTokenTimeSource timeSource,
        ICommunityAccessTokenIdSource tokenIdSource)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ObjectDisposedException.ThrowIf(repository.IsDisposed, repository);

        var emailAccountReader =
            new RepositoryEmailAccountReader(repository.Repository);
        return new(
            emailAccountReader,
            CommunityAuthenticatedTokenServiceComposition.Create(
                repository,
                signingKey,
                refreshHashKey,
                accessTokenOptions,
                timeSource,
                tokenIdSource));
    }

    internal ValueTask<AuthenticatedSignInCompletionResult> CompleteEmailAsync(
        EmailSignInResult signIn,
        DateTimeOffset authenticatedAt,
        CancellationToken cancellationToken) =>
        CompleteAsync(
            coordinator => coordinator.CompleteEmailAsync(
                signIn,
                authenticatedAt,
                cancellationToken),
            cancellationToken);

    internal ValueTask<AuthenticatedSignInCompletionResult>
        CompleteExternalIdentityAsync(
            CreateOrLinkIdentityResult result,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken) =>
        CompleteAsync(
            coordinator => coordinator.CompleteExternalIdentityAsync(
                result,
                authenticatedAt,
                cancellationToken),
            cancellationToken);

    ValueTask<AuthenticatedSignInCompletionResult>
        ICommunityExternalIdentitySignInCompletion.CompleteAsync(
            CreateOrLinkIdentityResult result,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken) =>
        CompleteExternalIdentityAsync(
            result,
            authenticatedAt,
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Interlocked.Exchange(ref coordinator, null) is null)
            {
                return;
            }

            var ownedTokenService =
                Interlocked.Exchange(ref tokenService, null);
            if (ownedTokenService is not null)
            {
                await ownedTokenService.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityAuthenticatedSignInComposition)} {{ " +
        $"Repository = [REDACTED], SigningKey = [REDACTED], " +
        $"RefreshHashKey = [REDACTED], TokenService = [REDACTED], " +
        $"Disposed = {IsDisposed} }}";

    private async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        Func<AuthenticatedSignInFlowCoordinator,
            ValueTask<AuthenticatedSignInCompletionResult>> operation,
        CancellationToken cancellationToken)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = coordinator ??
                throw new ObjectDisposedException(
                    nameof(CommunityAuthenticatedSignInComposition));
            return await operation(current).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    private sealed class RepositoryEmailAccountReader(
        IIdentityRepositoryReader repository) : IEmailSignInAccountReader
    {
        public ValueTask<UserAccount?> FindByIdAsync(
            Guid userAccountId,
            CancellationToken cancellationToken) =>
            repository.GetAccountAsync(userAccountId, cancellationToken);
    }
}
