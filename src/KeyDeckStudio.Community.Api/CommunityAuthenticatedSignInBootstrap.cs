using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal enum CommunityAuthenticatedSignInBootstrapFailure
{
    None = 0,
    InvalidPersistenceIntent = 1,
    ConnectionSecretUnavailable = 2,
    InvalidConnectionPayload = 3,
    ProviderRejected = 4,
    SigningKeyUnavailable = 5,
    InvalidSigningKey = 6,
    RefreshHashKeyUnavailable = 7,
    InvalidRefreshHashKey = 8,
    CompositionUnavailable = 9,
}

internal sealed record CommunityAuthenticatedSignInBootstrapResult(
    bool IsValid,
    CommunityAuthenticatedSignInBootstrapFailure Failure,
    CommunityAuthenticatedSignInComposition? Composition)
{
    internal IIdentityWorkflowRepository? Repository { get; init; }

    public override string ToString() =>
        $"{nameof(CommunityAuthenticatedSignInBootstrapResult)} {{ " +
        $"IsValid = {IsValid}, Failure = {Failure}, " +
        $"Composition = {(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Resolves an unopened repository and both token keys into one owned,
/// unregistered authenticated sign-in composition.
/// </summary>
internal static class CommunityAuthenticatedSignInBootstrap
{
    internal static async ValueTask<
        CommunityAuthenticatedSignInBootstrapResult> CreateAsync(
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
        ArgumentNullException.ThrowIfNull(persistenceIntent);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(signingKeyReference);
        ArgumentNullException.ThrowIfNull(refreshHashKeyReference);
        ArgumentNullException.ThrowIfNull(accessTokenOptions);
        ArgumentNullException.ThrowIfNull(timeSource);
        ArgumentNullException.ThrowIfNull(tokenIdSource);
        if (!CommunityIdentityPersistenceIntentValidator.IsValid(
            persistenceIntent))
        {
            return Failure(
                CommunityAuthenticatedSignInBootstrapFailure
                    .InvalidPersistenceIntent);
        }

        ValidateInputs(
            persistenceIntent,
            resolver,
            signingKeyReference,
            refreshHashKeyReference,
            connectionResolutionTimeout,
            keyResolutionTimeout,
            accessTokenOptions,
            timeSource,
            tokenIdSource);

        var repository =
            await CommunityIdentityRepositoryBootstrap.CreateAsync(
                persistenceIntent,
                resolver,
                connectionResolutionTimeout,
                cancellationToken).ConfigureAwait(false);
        if (!repository.IsValid || repository.Composition is null)
        {
            return Failure(Map(repository.Failure));
        }

        var workflowRepository = repository.Composition.Repository;
        var signIn = await CommunityAuthenticatedSignInBuilder.CreateAsync(
            repository.Composition,
            resolver,
            signingKeyReference,
            refreshHashKeyReference,
            keyResolutionTimeout,
            accessTokenOptions,
            timeSource,
            tokenIdSource,
            cancellationToken).ConfigureAwait(false);
        return signIn.IsValid && signIn.Composition is not null
            ? new(
                true,
                CommunityAuthenticatedSignInBootstrapFailure.None,
                signIn.Composition)
            {
                Repository = workflowRepository,
            }
            : Failure(Map(signIn.Failure));
    }

    private static void ValidateInputs(
        CommunityIdentityPersistenceIntentConfiguration persistenceIntent,
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference signingKeyReference,
        ProtectedConfigurationReference refreshHashKeyReference,
        TimeSpan connectionResolutionTimeout,
        TimeSpan keyResolutionTimeout,
        CommunityAccessTokenIssuanceOptions accessTokenOptions,
        ICommunityAccessTokenTimeSource timeSource,
        ICommunityAccessTokenIdSource tokenIdSource)
    {
        ValidateReference(signingKeyReference);
        ValidateReference(refreshHashKeyReference);
        var connectionReference = persistenceIntent.ConnectionReference!;
        if (connectionReference == signingKeyReference ||
            connectionReference == refreshHashKeyReference ||
            signingKeyReference == refreshHashKeyReference)
        {
            throw new ArgumentException(
                "Connection, signing and refresh-hash references must be distinct.",
                nameof(refreshHashKeyReference));
        }

        ValidateTimeout(
            connectionResolutionTimeout,
            nameof(connectionResolutionTimeout));
        ValidateTimeout(keyResolutionTimeout, nameof(keyResolutionTimeout));
    }

    private static void ValidateReference(
        ProtectedConfigurationReference reference) =>
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = reference,
            });

    private static void ValidateTimeout(TimeSpan timeout, string parameterName)
    {
        if (timeout <= TimeSpan.Zero ||
            timeout >
                BoundedProtectedConfigurationReferenceResolver.MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    private static CommunityAuthenticatedSignInBootstrapFailure Map(
        CommunityIdentityRepositoryBootstrapFailure failure) =>
        failure switch
        {
            CommunityIdentityRepositoryBootstrapFailure.InvalidIntent =>
                CommunityAuthenticatedSignInBootstrapFailure
                    .InvalidPersistenceIntent,
            CommunityIdentityRepositoryBootstrapFailure
                .ConnectionSecretUnavailable =>
                CommunityAuthenticatedSignInBootstrapFailure
                    .ConnectionSecretUnavailable,
            CommunityIdentityRepositoryBootstrapFailure
                .InvalidConnectionPayload =>
                CommunityAuthenticatedSignInBootstrapFailure
                    .InvalidConnectionPayload,
            CommunityIdentityRepositoryBootstrapFailure.ProviderRejected =>
                CommunityAuthenticatedSignInBootstrapFailure.ProviderRejected,
            _ => CommunityAuthenticatedSignInBootstrapFailure.ProviderRejected,
        };

    private static CommunityAuthenticatedSignInBootstrapFailure Map(
        CommunityAuthenticatedTokenServiceBuildFailure failure) =>
        failure switch
        {
            CommunityAuthenticatedTokenServiceBuildFailure
                .SigningKeyUnavailable =>
                CommunityAuthenticatedSignInBootstrapFailure
                    .SigningKeyUnavailable,
            CommunityAuthenticatedTokenServiceBuildFailure.InvalidSigningKey =>
                CommunityAuthenticatedSignInBootstrapFailure.InvalidSigningKey,
            CommunityAuthenticatedTokenServiceBuildFailure
                .RefreshHashKeyUnavailable =>
                CommunityAuthenticatedSignInBootstrapFailure
                    .RefreshHashKeyUnavailable,
            CommunityAuthenticatedTokenServiceBuildFailure
                .InvalidRefreshHashKey =>
                CommunityAuthenticatedSignInBootstrapFailure
                    .InvalidRefreshHashKey,
            _ => CommunityAuthenticatedSignInBootstrapFailure
                .CompositionUnavailable,
        };

    private static CommunityAuthenticatedSignInBootstrapResult Failure(
        CommunityAuthenticatedSignInBootstrapFailure failure) =>
        new(false, failure, null);
}
