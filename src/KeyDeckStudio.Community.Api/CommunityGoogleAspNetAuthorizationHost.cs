using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owned unregistered ASP.NET boundary for Google authorization preparation and callback handling.
/// </summary>
internal sealed class CommunityGoogleAspNetAuthorizationHost : IDisposable
{
    private readonly CommunityGoogleAuthorizationHostComposition host;
    private readonly TimeProvider timeProvider;
    private int disposed;

    private CommunityGoogleAspNetAuthorizationHost(
        CommunityGoogleAuthorizationHostComposition host,
        TimeProvider timeProvider)
    {
        this.host = host;
        this.timeProvider = timeProvider;
    }

    internal static CommunityGoogleAspNetAuthorizationHost Create(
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
        ArgumentNullException.ThrowIfNull(timeProvider);
        var host = CommunityGoogleAuthorizationHostComposition.Create(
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
            return new CommunityGoogleAspNetAuthorizationHost(host, timeProvider);
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    internal CommunityGoogleAuthorizationPreparationResult? PrepareAttempt(
        CommunityGoogleAuthorizationPreparationRequest request)
    {
        ThrowIfDisposed();
        return host.PrepareAttempt(request);
    }

    internal bool PrepareAndWriteStart(
        CommunityGoogleAuthorizationPreparationRequest request,
        HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        ThrowIfDisposed();
        context.RequestAborted.ThrowIfCancellationRequested();
        var preparation = host.PrepareAttempt(request);
        if (preparation is null)
        {
            return false;
        }

        CommunityGoogleAspNetAuthorizationStartWriter.WriteAndDispose(
            preparation,
            context.Response,
            context.RequestAborted);
        return true;
    }

    internal async ValueTask HandleCallbackAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ThrowIfDisposed();
        var cancellationToken = context.RequestAborted;
        cancellationToken.ThrowIfCancellationRequested();
        var sink = new CommunityGoogleAspNetCallbackResponseSink(context.Response);
        if (!CommunityGoogleAspNetCallbackRequestReader.TryRead(
                context.Request,
                timeProvider.GetUtcNow(),
                out var lease))
        {
            await CommunityGoogleCallbackResponseWriter.WriteAsync(
                CommunityGoogleCallbackBrowserResponsePolicy.Create(
                    new CommunityGoogleCallbackCompletionResult(
                        CommunityGoogleCallbackCompletionStatus.Failed,
                        null)),
                sink,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var ownedLease = lease ??
            throw new InvalidOperationException(
                "Successful ASP.NET callback parsing must return an owned request.");
        using (ownedLease)
        {
            await host.HandleCallbackAsync(
                ownedLease.Request,
                sink,
                cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            host.Dispose();
        }
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
}
