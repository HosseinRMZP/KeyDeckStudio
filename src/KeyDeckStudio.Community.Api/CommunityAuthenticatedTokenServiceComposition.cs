using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owns the complete unregistered access/refresh session-bootstrap boundary.
/// </summary>
internal sealed class CommunityAuthenticatedTokenServiceComposition :
    IAuthenticatedTokenPairService,
    IAsyncDisposable
{
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private readonly IAsyncDisposable repositoryLifetime;
    private readonly CommunityEs256SigningKeyHandle signingKey;
    private readonly CommunityRefreshTokenHashKeyHandle refreshHashKey;
    private OwnedAuthenticatedTokenPairCoordinator? coordinator;

    internal CommunityAuthenticatedTokenServiceComposition(
        IAsyncDisposable repositoryLifetime,
        IAuthenticatedSessionBootstrapWriter sessionWriter,
        IAuthenticatedAccountSecurityStateReader securityStateReader,
        CommunityEs256SigningKeyHandle signingKey,
        CommunityRefreshTokenHashKeyHandle refreshHashKey,
        CommunityAccessTokenIssuanceOptions accessTokenOptions,
        ICommunityAccessTokenTimeSource timeSource,
        ICommunityAccessTokenIdSource tokenIdSource)
    {
        ArgumentNullException.ThrowIfNull(repositoryLifetime);
        ArgumentNullException.ThrowIfNull(sessionWriter);
        ArgumentNullException.ThrowIfNull(securityStateReader);
        ArgumentNullException.ThrowIfNull(signingKey);
        ArgumentNullException.ThrowIfNull(refreshHashKey);
        ObjectDisposedException.ThrowIf(signingKey.IsDisposed, signingKey);
        ObjectDisposedException.ThrowIf(refreshHashKey.IsDisposed, refreshHashKey);

        var accessCoordinator = new CommunityAccessTokenIssuanceCoordinator(
            accessTokenOptions,
            timeSource,
            tokenIdSource,
            signingKey);
        var accessIssuer = new CommunityOwnedAccessTokenIssuer(
            accessCoordinator,
            securityStateReader);

        this.repositoryLifetime = repositoryLifetime;
        this.signingKey = signingKey;
        this.refreshHashKey = refreshHashKey;
        coordinator = new OwnedAuthenticatedTokenPairCoordinator(
            new CommunityRefreshCredentialLeaseFactory(refreshHashKey),
            accessIssuer,
            sessionWriter);
    }

    internal bool IsDisposed => Volatile.Read(ref coordinator) is null;

    internal static CommunityAuthenticatedTokenServiceComposition Create(
        CommunityIdentityRepositoryComposition repository,
        CommunityEs256SigningKeyHandle signingKey,
        CommunityRefreshTokenHashKeyHandle refreshHashKey,
        CommunityAccessTokenIssuanceOptions accessTokenOptions,
        ICommunityAccessTokenTimeSource timeSource,
        ICommunityAccessTokenIdSource tokenIdSource)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ObjectDisposedException.ThrowIf(repository.IsDisposed, repository);
        return new(
            repository,
            repository.SessionBootstrapWriter,
            repository.AccountSecurityStateReader,
            signingKey,
            refreshHashKey,
            accessTokenOptions,
            timeSource,
            tokenIdSource);
    }

    internal async ValueTask<OwnedAuthenticatedTokenPairResult> CreateAsync(
        AuthenticatedSessionBootstrapRequest request,
        CancellationToken cancellationToken)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = coordinator ??
                throw new ObjectDisposedException(
                    nameof(CommunityAuthenticatedTokenServiceComposition));
            return await current.CreateAsync(
                request,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    ValueTask<OwnedAuthenticatedTokenPairResult>
        IAuthenticatedTokenPairService.CreateAsync(
            AuthenticatedSessionBootstrapRequest request,
            CancellationToken cancellationToken) =>
        CreateAsync(request, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Interlocked.Exchange(ref coordinator, null) is null)
            {
                return;
            }

            try
            {
                await repositoryLifetime.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                try
                {
                    signingKey.Dispose();
                }
                finally
                {
                    refreshHashKey.Dispose();
                }
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityAuthenticatedTokenServiceComposition)} {{ " +
        $"Repository = [REDACTED], SigningKey = [REDACTED], " +
        $"RefreshHashKey = [REDACTED], Disposed = {IsDisposed} }}";
}
