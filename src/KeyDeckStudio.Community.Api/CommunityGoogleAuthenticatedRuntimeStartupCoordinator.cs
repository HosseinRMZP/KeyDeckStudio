using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Explicit unregistered seam for creating the two owned outbound handlers.
/// </summary>
internal interface ICommunityGoogleAuthenticatedRuntimeHandlerFactory
{
    ValueTask<HttpMessageHandler> CreateTokenEndpointHandlerAsync(
        CancellationToken cancellationToken);

    ValueTask<HttpMessageHandler> CreateJwksHandlerAsync(
        CancellationToken cancellationToken);
}

/// <summary>
/// Unregistered configuration-to-runtime coordinator. It grants no route or
/// host registration authority.
/// </summary>
internal static class CommunityGoogleAuthenticatedRuntimeStartupCoordinator
{
    internal static async ValueTask<
        CommunityGoogleAuthenticatedRuntimeBootstrapResult> CreateAsync(
            IConfiguration configuration,
            ICommunityGoogleAuthenticatedRuntimeHandlerFactory handlerFactory,
            ICommunityExternalIdentityRegistrationMaterialSource? materialSource,
            IProtectedConfigurationReferenceResolver? resolver,
            ICommunityAccessTokenTimeSource? timeSource,
            ICommunityAccessTokenIdSource? tokenIdSource,
            TimeProvider? timeProvider,
            ICommunityGoogleAuthorizationEntropySource? entropySource,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(handlerFactory);

        var capability =
            CommunityApiIdentityConfigurationLoader.Load(configuration);
        var persistence =
            CommunityIdentityPersistenceIntentConfigurationLoader.Load(
                configuration);
        var activation =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                configuration);

        if (!capability.IsValid ||
            !persistence.IsValid ||
            !activation.IsValid)
        {
            return Invalid();
        }

        var plan =
            CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
                capability.Configuration,
                persistence.Configuration,
                activation.Intent);
        if (!plan.IsAdmissible ||
            materialSource is null ||
            resolver is null ||
            timeSource is null ||
            tokenIdSource is null ||
            timeProvider is null ||
            entropySource is null)
        {
            return Invalid();
        }

        cancellationToken.ThrowIfCancellationRequested();
        var tokenEndpointHandler = await handlerFactory
            .CreateTokenEndpointHandlerAsync(cancellationToken)
            .ConfigureAwait(false);
        if (tokenEndpointHandler is null)
        {
            return Invalid();
        }

        HttpMessageHandler? jwksHandler;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            jwksHandler = await handlerFactory
                .CreateJwksHandlerAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            tokenEndpointHandler.Dispose();
            throw;
        }

        if (jwksHandler is null)
        {
            tokenEndpointHandler.Dispose();
            return Invalid();
        }

        return await CommunityGoogleAuthenticatedRuntimeBootstrap.CreateAsync(
                plan,
                tokenEndpointHandler,
                jwksHandler,
                materialSource,
                resolver,
                timeSource,
                tokenIdSource,
                timeProvider,
                entropySource,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static CommunityGoogleAuthenticatedRuntimeBootstrapResult Invalid() =>
        CommunityGoogleAuthenticatedRuntimeBootstrapResult.Invalid();
}
