using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed record
    CommunityGooglePreparationAuthenticatedCallbackBuildResult(
        bool IsValid,
        CommunityAuthenticatedSignInBootstrapFailure Failure,
        CommunityGooglePreparationAuthenticatedCallbackComposition? Composition)
{
    public override string ToString() =>
        $"{nameof(CommunityGooglePreparationAuthenticatedCallbackBuildResult)} {{ " +
        $"IsValid = {IsValid}, Failure = {Failure}, " +
        $"Composition = {(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Builds the final owned callback request composition from four distinct
/// protected references and two owned fixed-endpoint handlers.
/// </summary>
internal static class CommunityGoogleAuthenticatedCallbackRequestBuilder
{
    internal static async ValueTask<
        CommunityGooglePreparationAuthenticatedCallbackBuildResult> CreateAsync(
            HttpMessageHandler tokenEndpointHandler,
            HttpMessageHandler jwksHandler,
            ICommunityExternalIdentityRegistrationMaterialSource materialSource,
            CommunityIdentityPersistenceIntentConfiguration persistenceIntent,
            IProtectedConfigurationReferenceResolver resolver,
            ProtectedConfigurationReference registrationReference,
            ProtectedConfigurationReference signingKeyReference,
            ProtectedConfigurationReference refreshHashKeyReference,
            string expectedClientId,
            TimeSpan registrationResolutionTimeout,
            TimeSpan tokenRequestTimeout,
            TimeSpan jwksRequestTimeout,
            TimeSpan connectionResolutionTimeout,
            TimeSpan keyResolutionTimeout,
            CommunityAccessTokenIssuanceOptions accessTokenOptions,
            ICommunityAccessTokenTimeSource timeSource,
            ICommunityAccessTokenIdSource tokenIdSource,
            TimeProvider timeProvider,
            ICommunityGoogleAuthorizationEntropySource entropySource,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokenEndpointHandler);
        ArgumentNullException.ThrowIfNull(jwksHandler);
        ArgumentNullException.ThrowIfNull(materialSource);
        ArgumentNullException.ThrowIfNull(persistenceIntent);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(registrationReference);
        ArgumentNullException.ThrowIfNull(signingKeyReference);
        ArgumentNullException.ThrowIfNull(refreshHashKeyReference);
        ArgumentNullException.ThrowIfNull(accessTokenOptions);
        ArgumentNullException.ThrowIfNull(timeSource);
        ArgumentNullException.ThrowIfNull(tokenIdSource);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(entropySource);

        if (ReferenceEquals(tokenEndpointHandler, jwksHandler))
        {
            tokenEndpointHandler.Dispose();
            return Failure(
                CommunityAuthenticatedSignInBootstrapFailure
                    .CompositionUnavailable);
        }

        try
        {
            if (!CommunityIdentityPersistenceIntentValidator.IsValid(
                persistenceIntent))
            {
                DisposeHandlers(tokenEndpointHandler, jwksHandler);
                return Failure(
                    CommunityAuthenticatedSignInBootstrapFailure
                        .InvalidPersistenceIntent);
            }

            ValidateDistinctReferences(
                persistenceIntent.ConnectionReference!,
                registrationReference,
                signingKeyReference,
                refreshHashKeyReference);
        }
        catch
        {
            DisposeHandlers(tokenEndpointHandler, jwksHandler);
            throw;
        }

        var callbackFlow =
            CommunityGoogleAuthorizationCallbackFlowComposition.Create(
                tokenEndpointHandler,
                jwksHandler,
                resolver,
                registrationReference,
                expectedClientId,
                registrationResolutionTimeout,
                tokenRequestTimeout,
                jwksRequestTimeout,
                timeProvider,
                disposeHandlers: true,
                entropySource: entropySource);

        var built = await CommunityGoogleAuthenticatedCallbackRequestBootstrap
            .CreateAsync(
                callbackFlow,
                materialSource,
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
        if (!built.IsValid || built.Composition is null)
        {
            return Failure(built.Failure);
        }

        try
        {
            return new(
                true,
                CommunityAuthenticatedSignInBootstrapFailure.None,
                new CommunityGooglePreparationAuthenticatedCallbackComposition(
                    callbackFlow,
                    built.Composition));
        }
        catch
        {
            await built.Composition.DisposeAsync().ConfigureAwait(false);
            return Failure(
                CommunityAuthenticatedSignInBootstrapFailure
                    .CompositionUnavailable);
        }
    }

    private static void ValidateDistinctReferences(
        ProtectedConfigurationReference connectionReference,
        ProtectedConfigurationReference registrationReference,
        ProtectedConfigurationReference signingKeyReference,
        ProtectedConfigurationReference refreshHashKeyReference)
    {
        ValidateReference(registrationReference);
        ValidateReference(signingKeyReference);
        ValidateReference(refreshHashKeyReference);
        if (registrationReference == connectionReference ||
            registrationReference == signingKeyReference ||
            registrationReference == refreshHashKeyReference ||
            connectionReference == signingKeyReference ||
            connectionReference == refreshHashKeyReference ||
            signingKeyReference == refreshHashKeyReference)
        {
            throw new ArgumentException(
                "Registration, connection, signing and refresh-hash references " +
                "must be distinct.",
                nameof(refreshHashKeyReference));
        }
    }

    private static void ValidateReference(
        ProtectedConfigurationReference reference) =>
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = reference,
            });

    private static void DisposeHandlers(
        HttpMessageHandler tokenEndpointHandler,
        HttpMessageHandler jwksHandler)
    {
        if (ReferenceEquals(tokenEndpointHandler, jwksHandler))
        {
            tokenEndpointHandler.Dispose();
            return;
        }

        try
        {
            tokenEndpointHandler.Dispose();
        }
        finally
        {
            jwksHandler.Dispose();
        }
    }

    private static CommunityGooglePreparationAuthenticatedCallbackBuildResult
        Failure(CommunityAuthenticatedSignInBootstrapFailure failure) =>
        new(false, failure, null);
}
