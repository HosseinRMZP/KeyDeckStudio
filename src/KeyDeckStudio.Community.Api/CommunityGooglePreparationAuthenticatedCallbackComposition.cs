using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owns authorization-attempt preparation and bounded authenticated callback
/// completion over one shared unregistered flow lifetime.
/// </summary>
internal sealed class CommunityGooglePreparationAuthenticatedCallbackComposition :
    ICommunityGoogleAuthorizationAttemptPreparationFlow,
    IAsyncDisposable
{
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private CommunityGoogleAuthorizationPreparationRequestAdapter? preparation;
    private CommunityGoogleAuthenticatedCallbackRequestComposition? callback;

    internal CommunityGooglePreparationAuthenticatedCallbackComposition(
        ICommunityOwnedGooglePreparationAuthenticatedSignInFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        preparation = new(flow);
        callback = new(flow);
    }

    internal CommunityGooglePreparationAuthenticatedCallbackComposition(
        ICommunityGoogleAuthorizationAttemptPreparationFlow preparation,
        CommunityGoogleAuthenticatedCallbackRequestComposition callback)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(callback);
        ObjectDisposedException.ThrowIf(callback.IsDisposed, callback);
        this.preparation = new(preparation);
        this.callback = callback;
    }

    internal bool IsDisposed => Volatile.Read(ref callback) is null;

    internal async ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        PrepareAsync(
            CommunityGoogleAuthorizationPreparationRequest request,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = preparation ??
                throw new ObjectDisposedException(
                    nameof(
                        CommunityGooglePreparationAuthenticatedCallbackComposition));
            return await current.PrepareAsync(
                request,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        ICommunityGoogleAuthorizationAttemptPreparationFlow.PrepareAsync(
            CommunityGoogleAuthorizationPreparationRequest request,
            CancellationToken cancellationToken) =>
        PrepareAsync(request, cancellationToken);

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleCallbackRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = callback ??
                throw new ObjectDisposedException(
                    nameof(
                        CommunityGooglePreparationAuthenticatedCallbackComposition));
            return await current.CompleteAsync(
                request,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            Interlocked.Exchange(ref preparation, null);
            var owned = Interlocked.Exchange(ref callback, null);
            if (owned is not null)
            {
                await owned.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGooglePreparationAuthenticatedCallbackComposition)} {{ " +
        $"Preparation = [REDACTED], Callback = [REDACTED], " +
        $"Disposed = {IsDisposed} }}";
}
