using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed class CommunityGoogleAuthenticatedRuntimeBootstrapResult
{
    private CommunityGoogleAuthenticatedRuntimeBootstrapResult(
        CommunityGooglePreparationAuthenticatedCallbackComposition? composition,
        Uri? publicHttpsOrigin,
        string? expectedGoogleClientId)
    {
        Composition = composition;
        PublicHttpsOrigin = publicHttpsOrigin;
        ExpectedGoogleClientId = expectedGoogleClientId;
    }

    internal bool IsValid =>
        Composition is not null &&
        PublicHttpsOrigin is not null &&
        ExpectedGoogleClientId is not null;

    internal CommunityGooglePreparationAuthenticatedCallbackComposition?
        Composition { get; }

    internal Uri? PublicHttpsOrigin { get; }

    internal string? ExpectedGoogleClientId { get; }

    internal static CommunityGoogleAuthenticatedRuntimeBootstrapResult Valid(
        CommunityGooglePreparationAuthenticatedCallbackComposition composition,
        Uri publicHttpsOrigin,
        string expectedGoogleClientId) =>
        new(composition, publicHttpsOrigin, expectedGoogleClientId);

    internal static CommunityGoogleAuthenticatedRuntimeBootstrapResult Invalid()
        => new(null, null, null);

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeBootstrapResult)} {{ " +
        $"IsValid = {IsValid}, Composition = " +
        $"{(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Unregistered ownership bridge from one admitted non-secret plan to the final
/// authenticated Google builder.
/// </summary>
internal static class CommunityGoogleAuthenticatedRuntimeBootstrap
{
    internal static async ValueTask<
        CommunityGoogleAuthenticatedRuntimeBootstrapResult> CreateAsync(
            CommunityGoogleAuthenticatedRuntimeActivationPlan plan,
            HttpMessageHandler tokenEndpointHandler,
            HttpMessageHandler jwksHandler,
            ICommunityExternalIdentityRegistrationMaterialSource? materialSource,
            IProtectedConfigurationReferenceResolver? resolver,
            ICommunityAccessTokenTimeSource? timeSource,
            ICommunityAccessTokenIdSource? tokenIdSource,
            TimeProvider? timeProvider,
            ICommunityGoogleAuthorizationEntropySource? entropySource,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokenEndpointHandler);
        ArgumentNullException.ThrowIfNull(jwksHandler);
        if (!IsComplete(
                plan,
                materialSource,
                resolver,
                timeSource,
                tokenIdSource,
                timeProvider,
                entropySource))
        {
            DisposeHandlers(tokenEndpointHandler, jwksHandler);
            return Invalid();
        }

        var activation = plan.ActivationIntent!;
        var built = await CommunityGoogleAuthenticatedCallbackRequestBuilder
            .CreateAsync(
                tokenEndpointHandler,
                jwksHandler,
                materialSource!,
                plan.PersistenceIntent!,
                resolver!,
                activation.ProviderRegistrationReference!,
                activation.SigningKeyReference!,
                activation.RefreshHashKeyReference!,
                plan.ExpectedGoogleClientId!,
                activation.RegistrationResolutionTimeout,
                activation.TokenRequestTimeout,
                activation.JwksRequestTimeout,
                activation.ConnectionResolutionTimeout,
                activation.KeyResolutionTimeout,
                plan.AccessTokenOptions!,
                timeSource!,
                tokenIdSource!,
                timeProvider!,
                entropySource!,
                cancellationToken).ConfigureAwait(false);

        return built.IsValid && built.Composition is not null
            ? CommunityGoogleAuthenticatedRuntimeBootstrapResult.Valid(
                built.Composition,
                plan.PublicHttpsOrigin!,
                plan.ExpectedGoogleClientId!)
            : Invalid();
    }

    private static bool IsComplete(
        CommunityGoogleAuthenticatedRuntimeActivationPlan? plan,
        ICommunityExternalIdentityRegistrationMaterialSource? materialSource,
        IProtectedConfigurationReferenceResolver? resolver,
        ICommunityAccessTokenTimeSource? timeSource,
        ICommunityAccessTokenIdSource? tokenIdSource,
        TimeProvider? timeProvider,
        ICommunityGoogleAuthorizationEntropySource? entropySource) =>
        plan is
        {
            IsAdmissible: true,
            PublicHttpsOrigin: not null,
            ExpectedGoogleClientId: not null,
            AccessTokenOptions: not null,
            PersistenceIntent: not null,
            ActivationIntent: { IsConfigured: true },
        } &&
        materialSource is not null &&
        resolver is not null &&
        timeSource is not null &&
        tokenIdSource is not null &&
        timeProvider is not null &&
        entropySource is not null;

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

    private static CommunityGoogleAuthenticatedRuntimeBootstrapResult Invalid() =>
        CommunityGoogleAuthenticatedRuntimeBootstrapResult.Invalid();
}
