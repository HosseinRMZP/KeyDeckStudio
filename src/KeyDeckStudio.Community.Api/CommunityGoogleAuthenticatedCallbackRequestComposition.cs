using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owns the unregistered bounded request-to-authenticated-sign-in boundary.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedCallbackRequestComposition :
    IAsyncDisposable
{
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow? flow;
    private CommunityGoogleAuthenticatedCallbackRequestAdapter? adapter;

    internal CommunityGoogleAuthenticatedCallbackRequestComposition(
        ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        this.flow = flow;
        adapter = new(flow);
    }

    internal bool IsDisposed => Volatile.Read(ref adapter) is null;

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleCallbackRequest request,
        CancellationToken cancellationToken)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = adapter ??
                throw new ObjectDisposedException(
                    nameof(CommunityGoogleAuthenticatedCallbackRequestComposition));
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
            if (Interlocked.Exchange(ref adapter, null) is null)
            {
                return;
            }

            var owned = Interlocked.Exchange(ref flow, null);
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
        $"{nameof(CommunityGoogleAuthenticatedCallbackRequestComposition)} {{ " +
        $"Flow = [REDACTED], Disposed = {IsDisposed} }}";
}
