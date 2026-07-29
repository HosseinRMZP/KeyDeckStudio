using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed record CommunityGoogleAuthenticatedCallbackRequestBootstrapResult(
    bool IsValid,
    CommunityAuthenticatedSignInBootstrapFailure Failure,
    CommunityGoogleAuthenticatedCallbackRequestComposition? Composition)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedCallbackRequestBootstrapResult)} {{ " +
        $"IsValid = {IsValid}, Failure = {Failure}, " +
        $"Composition = {(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Transfers an owned callback flow and protected sign-in references into the
/// final unregistered authenticated callback request composition.
/// </summary>
internal static class CommunityGoogleAuthenticatedCallbackRequestBootstrap
{
    internal static async ValueTask<
        CommunityGoogleAuthenticatedCallbackRequestBootstrapResult> CreateAsync(
            ICommunityOwnedGoogleCallbackCompletionFlow callbackFlow,
            ICommunityExternalIdentityRegistrationMaterialSource materialSource,
            CommunityIdentityPersistenceIntentConfiguration persistenceIntent,
            IProtectedConfigurationReferenceResolver resolver,
            ProtectedConfigurationReference signingKeyReference,
            ProtectedConfigurationReference refreshHashKeyReference,
            TimeSpan connectionResolutionTimeout,
            TimeSpan keyResolutionTimeout,
            CommunityAccessTokenIssuanceOptions accessTokenOptions,
            ICommunityAccessTokenTimeSource timeSource,
            ICommunityAccessTokenIdSource tokenIdSource,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(callbackFlow);
        ArgumentNullException.ThrowIfNull(materialSource);

        CommunityAuthenticatedSignInBootstrapResult signIn;
        try
        {
            signIn = await CommunityAuthenticatedSignInBootstrap.CreateAsync(
                persistenceIntent,
                resolver,
                signingKeyReference,
                refreshHashKeyReference,
                connectionResolutionTimeout,
                keyResolutionTimeout,
                accessTokenOptions,
                timeSource,
                tokenIdSource,
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            callbackFlow.Dispose();
            throw;
        }

        if (!signIn.IsValid ||
            signIn.Composition is null ||
            signIn.Repository is null)
        {
            callbackFlow.Dispose();
            if (signIn.Composition is not null)
            {
                await signIn.Composition.DisposeAsync().ConfigureAwait(false);
            }

            return Failure(signIn.Failure);
        }

        CommunityGoogleAuthenticatedSignInComposition googleSignIn;
        try
        {
            googleSignIn = new(
                callbackFlow,
                signIn.Repository,
                materialSource,
                signIn.Composition);
        }
        catch
        {
            callbackFlow.Dispose();
            await signIn.Composition.DisposeAsync().ConfigureAwait(false);
            return Failure(
                CommunityAuthenticatedSignInBootstrapFailure
                    .CompositionUnavailable);
        }

        try
        {
            return new(
                true,
                CommunityAuthenticatedSignInBootstrapFailure.None,
                new CommunityGoogleAuthenticatedCallbackRequestComposition(
                    googleSignIn));
        }
        catch
        {
            await googleSignIn.DisposeAsync().ConfigureAwait(false);
            return Failure(
                CommunityAuthenticatedSignInBootstrapFailure
                    .CompositionUnavailable);
        }
    }

    private static CommunityGoogleAuthenticatedCallbackRequestBootstrapResult
        Failure(CommunityAuthenticatedSignInBootstrapFailure failure) =>
        new(false, failure, null);
}
