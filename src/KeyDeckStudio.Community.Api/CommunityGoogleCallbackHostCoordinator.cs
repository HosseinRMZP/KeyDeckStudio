namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Fake-only host boundary joining bounded callback input to exact response output.
/// </summary>
internal sealed class CommunityGoogleCallbackHostCoordinator
{
    private readonly CommunityGoogleCallbackRequestAdapter requestAdapter;

    internal CommunityGoogleCallbackHostCoordinator(
        ICommunityGoogleDecodedCallbackFlow flow)
    {
        requestAdapter = new CommunityGoogleCallbackRequestAdapter(flow);
    }

    internal async ValueTask HandleAsync(
        CommunityGoogleCallbackRequest request,
        ICommunityGoogleCallbackResponseSink responseSink,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(responseSink);
        cancellationToken.ThrowIfCancellationRequested();
        var response = await requestAdapter.CompleteAsync(
            request,
            cancellationToken).ConfigureAwait(false);
        await CommunityGoogleCallbackResponseWriter.WriteAsync(
            response,
            responseSink,
            cancellationToken).ConfigureAwait(false);
    }
}
