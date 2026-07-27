using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owned unregistered authorization preparation and fake callback-host composition.
/// </summary>
internal sealed class CommunityGoogleAuthorizationHostComposition : IDisposable
{
    private readonly CommunityGoogleAuthorizationCallbackFlowComposition flow;
    private readonly CommunityGoogleCallbackHostCoordinator hostCoordinator;
    private int disposed;

    private CommunityGoogleAuthorizationHostComposition(
        CommunityGoogleAuthorizationCallbackFlowComposition flow)
    {
        this.flow = flow;
        hostCoordinator = new CommunityGoogleCallbackHostCoordinator(flow);
    }

    internal static CommunityGoogleAuthorizationHostComposition Create(
        HttpMessageHandler tokenEndpointHandler,
        HttpMessageHandler jwksHandler,
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan tokenRequestTimeout,
        TimeSpan jwksRequestTimeout,
        TimeProvider timeProvider,
        bool disposeHandlers = false,
        ICommunityTransientSecretBufferFactory? bufferFactory = null,
        ICommunityGoogleAuthorizationEntropySource? entropySource = null)
    {
        var flow = CommunityGoogleAuthorizationCallbackFlowComposition.Create(
            tokenEndpointHandler,
            jwksHandler,
            resolver,
            registrationReference,
            expectedClientId,
            secretResolutionTimeout,
            tokenRequestTimeout,
            jwksRequestTimeout,
            timeProvider,
            disposeHandlers,
            bufferFactory,
            entropySource);
        try
        {
            return new CommunityGoogleAuthorizationHostComposition(flow);
        }
        catch
        {
            flow.Dispose();
            throw;
        }
    }

    internal CommunityGoogleAuthorizationPreparationResult? PrepareAttempt(
        CommunityGoogleAuthorizationPreparationRequest request)
    {
        ThrowIfDisposed();
        return flow.PrepareAttempt(request);
    }

    internal ValueTask HandleCallbackAsync(
        CommunityGoogleCallbackRequest request,
        ICommunityGoogleCallbackResponseSink responseSink,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        return hostCoordinator.HandleAsync(request, responseSink, cancellationToken);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            flow.Dispose();
        }
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
}
