namespace KeyDeckStudio.Community.Api;

/// <summary>Completes one already decoded callback without owning borrowed inputs.</summary>
internal interface ICommunityGoogleDecodedCallbackFlow
{
    ValueTask<CommunityGoogleCallbackCompletionResult> CompleteDecodedQueryAsync(
        ProtectedConfigurationSecret callbackCorrelationReference,
        IReadOnlyList<KeyValuePair<string, string?>> parameters,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);
}

/// <summary>Framework-neutral borrowed callback input with redacted diagnostics.</summary>
internal sealed record CommunityGoogleCallbackRequest(
    ProtectedConfigurationSecret CallbackCorrelationReference,
    IReadOnlyList<KeyValuePair<string, string?>> DecodedQuery,
    DateTimeOffset ObservedAt)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleCallbackRequest)} {{ " +
        $"CallbackCorrelationReference = [REDACTED], DecodedQuery = [REDACTED], " +
        $"ObservedAt = [REDACTED] }}";
}

internal static class CommunityGoogleCallbackRequestPolicy
{
    private const int CorrelationLength = 43;

    internal static bool IsBounded(CommunityGoogleCallbackRequest request)
    {
        if (request.CallbackCorrelationReference is null ||
            request.CallbackCorrelationReference.IsDisposed ||
            request.CallbackCorrelationReference.Length != CorrelationLength ||
            request.DecodedQuery is null ||
            request.DecodedQuery.Count != 2 ||
            request.ObservedAt.Offset != TimeSpan.Zero)
        {
            return false;
        }

        var decodedCharacters = 0L;
        foreach (var pair in request.DecodedQuery)
        {
            if (pair.Key is null ||
                pair.Value is null ||
                pair.Key.Length is < 1 or > 16 ||
                pair.Value.Length is < 1 or > 2048)
            {
                return false;
            }

            decodedCharacters += pair.Key.Length + pair.Value.Length;
            if (decodedCharacters >
                CommunityGoogleAuthorizationCallbackQueryParser.MaximumDecodedCharacters)
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// Strict unregistered adapter from bounded decoded input to generic browser metadata.
/// </summary>
internal sealed class CommunityGoogleCallbackRequestAdapter
{
    private readonly ICommunityGoogleDecodedCallbackFlow flow;

    internal CommunityGoogleCallbackRequestAdapter(
        ICommunityGoogleDecodedCallbackFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        this.flow = flow;
    }

    internal async ValueTask<CommunityGoogleCallbackBrowserResponseDescriptor>
        CompleteAsync(
            CommunityGoogleCallbackRequest request,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!CommunityGoogleCallbackRequestPolicy.IsBounded(request))
        {
            return Failed();
        }

        CommunityGoogleCallbackCompletionResult completion;
        try
        {
            completion = await flow.CompleteDecodedQueryAsync(
                request.CallbackCorrelationReference,
                request.DecodedQuery,
                request.ObservedAt,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Failed();
        }

        try
        {
            return CommunityGoogleCallbackBrowserResponsePolicy.Create(completion);
        }
        catch (ArgumentException)
        {
            return Failed();
        }
    }

    private static CommunityGoogleCallbackBrowserResponseDescriptor Failed() =>
        CommunityGoogleCallbackBrowserResponsePolicy.Create(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Failed,
                null));
}
