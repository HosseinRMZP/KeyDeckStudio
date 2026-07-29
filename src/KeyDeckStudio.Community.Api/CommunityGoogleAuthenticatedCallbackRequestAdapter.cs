using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Completes one bounded decoded callback through authenticated sign-in.</summary>
internal interface ICommunityGoogleDecodedAuthenticatedSignInFlow
{
    ValueTask<AuthenticatedSignInCompletionResult> CompleteDecodedQueryAsync(
        ProtectedConfigurationSecret callbackCorrelationReference,
        IReadOnlyList<KeyValuePair<string, string?>> parameters,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);
}

/// <summary>Owned lifetime for decoded authenticated callback completion.</summary>
internal interface ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow :
    ICommunityGoogleDecodedAuthenticatedSignInFlow,
    IAsyncDisposable
{
}

internal interface ICommunityGoogleAuthorizationAttemptPreparationFlow
{
    ValueTask<CommunityGoogleAuthorizationPreparationResult?> PrepareAsync(
        CommunityGoogleAuthorizationPreparationRequest request,
        CancellationToken cancellationToken);
}

internal interface
    ICommunityOwnedGooglePreparationAuthenticatedSignInFlow :
    ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow,
    ICommunityGoogleAuthorizationAttemptPreparationFlow
{
}

/// <summary>
/// Strict unregistered adapter from bounded decoded input to owned sign-in output.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedCallbackRequestAdapter
{
    private readonly ICommunityGoogleDecodedAuthenticatedSignInFlow flow;

    internal CommunityGoogleAuthenticatedCallbackRequestAdapter(
        ICommunityGoogleDecodedAuthenticatedSignInFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        this.flow = flow;
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleCallbackRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!CommunityGoogleCallbackRequestPolicy.IsBounded(request))
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }

        try
        {
            return await flow.CompleteDecodedQueryAsync(
                request.CallbackCorrelationReference,
                request.DecodedQuery,
                request.ObservedAt,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }
    }
}
