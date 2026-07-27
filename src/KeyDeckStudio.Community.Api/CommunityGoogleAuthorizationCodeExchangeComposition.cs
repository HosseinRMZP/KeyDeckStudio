using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owned unregistered composition of the reviewed Google code-exchange path.
/// </summary>
internal sealed class CommunityGoogleAuthorizationCodeExchangeComposition :
    ICommunityGoogleAuthorizationCodeExchange,
    IDisposable
{
    private readonly CommunityGoogleHttpsTokenEndpointTransport transport;
    private readonly CommunityGoogleHttpsJwksSource jwksSource;
    private readonly CommunityGoogleAuthorizationCodeExchangeCoordinator coordinator;
    private int disposed;

    internal CommunityGoogleAuthorizationCodeExchangeComposition(
        HttpMessageHandler tokenEndpointHandler,
        HttpMessageHandler jwksHandler,
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan tokenRequestTimeout,
        TimeSpan jwksRequestTimeout,
        TimeProvider timeProvider,
        bool disposeHandlers = false)
    {
        ArgumentNullException.ThrowIfNull(tokenEndpointHandler);
        ArgumentNullException.ThrowIfNull(jwksHandler);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(registrationReference);
        ArgumentNullException.ThrowIfNull(timeProvider);

        CommunityGoogleHttpsTokenEndpointTransport? createdTransport = null;
        CommunityGoogleHttpsJwksSource? createdSource = null;
        try
        {
            createdTransport = new CommunityGoogleHttpsTokenEndpointTransport(
                tokenEndpointHandler,
                resolver,
                registrationReference,
                expectedClientId,
                secretResolutionTimeout,
                tokenRequestTimeout,
                disposeHandlers);
            createdSource = new CommunityGoogleHttpsJwksSource(
                jwksHandler,
                jwksRequestTimeout,
                disposeHandlers);
            var cache = new CommunityGoogleJwksSnapshotCache(
                createdSource,
                timeProvider);
            var verifier = new CommunityGoogleCachedJwksIdTokenVerifier(cache);
            coordinator = new CommunityGoogleAuthorizationCodeExchangeCoordinator(
                expectedClientId,
                createdTransport,
                verifier);
            transport = createdTransport;
            jwksSource = createdSource;
        }
        catch
        {
            createdSource?.Dispose();
            createdTransport?.Dispose();
            if (disposeHandlers && createdSource is null)
            {
                jwksHandler.Dispose();
            }

            if (disposeHandlers && createdTransport is null)
            {
                tokenEndpointHandler.Dispose();
            }

            throw;
        }
    }

    internal static CommunityGoogleAuthorizationCodeExchangeComposition CreateDefault(
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan tokenRequestTimeout,
        TimeSpan jwksRequestTimeout,
        TimeProvider? timeProvider = null)
    {
        SocketsHttpHandler? tokenHandler = null;
        SocketsHttpHandler? jwksHandler = null;
        try
        {
            tokenHandler =
                CommunityGoogleHttpsTokenEndpointTransport.CreateHardenedHandler(
                    tokenRequestTimeout);
            jwksHandler =
                CommunityGoogleHttpsJwksSource.CreateHardenedHandler(
                    jwksRequestTimeout);
            return new CommunityGoogleAuthorizationCodeExchangeComposition(
                tokenHandler,
                jwksHandler,
                resolver,
                registrationReference,
                expectedClientId,
                secretResolutionTimeout,
                tokenRequestTimeout,
                jwksRequestTimeout,
                timeProvider ?? TimeProvider.System,
                disposeHandlers: true);
        }
        catch
        {
            tokenHandler?.Dispose();
            jwksHandler?.Dispose();
            throw;
        }
    }

    public ValueTask<CommunityGoogleAuthorizationCodeExchangeResult>
        ExchangeAndVerifyAsync(
            CommunityGoogleAuthorizationCodeExchangeRequest request,
            CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref disposed) != 0,
            this);
        return coordinator.ExchangeAndVerifyAsync(request, cancellationToken);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            transport.Dispose();
            jwksSource.Dispose();
        }
    }
}
