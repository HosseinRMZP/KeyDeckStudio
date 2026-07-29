using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Internal non-secret plan produced only after exact configuration alignment.
/// It is not runtime readiness and carries no activation authority.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedRuntimeActivationPlan
{
    private CommunityGoogleAuthenticatedRuntimeActivationPlan(
        bool isAdmissible,
        Uri? publicHttpsOrigin,
        string? expectedGoogleClientId,
        CommunityAccessTokenIssuanceOptions? accessTokenOptions,
        CommunityIdentityPersistenceIntentConfiguration? persistenceIntent,
        CommunityGoogleAuthenticatedRuntimeActivationIntent? activationIntent)
    {
        IsAdmissible = isAdmissible;
        PublicHttpsOrigin = publicHttpsOrigin;
        ExpectedGoogleClientId = expectedGoogleClientId;
        AccessTokenOptions = accessTokenOptions;
        PersistenceIntent = persistenceIntent;
        ActivationIntent = activationIntent;
    }

    internal static CommunityGoogleAuthenticatedRuntimeActivationPlan Disabled
        { get; } =
        new(false, null, null, null, null, null);

    internal bool IsAdmissible { get; }

    internal Uri? PublicHttpsOrigin { get; }

    internal string? ExpectedGoogleClientId { get; }

    internal CommunityAccessTokenIssuanceOptions? AccessTokenOptions { get; }

    internal CommunityIdentityPersistenceIntentConfiguration?
        PersistenceIntent { get; }

    internal CommunityGoogleAuthenticatedRuntimeActivationIntent?
        ActivationIntent { get; }

    internal static CommunityGoogleAuthenticatedRuntimeActivationPlan Admit(
        Uri publicHttpsOrigin,
        string expectedGoogleClientId,
        CommunityAccessTokenIssuanceOptions accessTokenOptions,
        CommunityIdentityPersistenceIntentConfiguration persistenceIntent,
        CommunityGoogleAuthenticatedRuntimeActivationIntent activationIntent) =>
        new(
            true,
            publicHttpsOrigin,
            expectedGoogleClientId,
            accessTokenOptions,
            persistenceIntent,
            activationIntent);

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeActivationPlan)} {{ " +
        $"Admissible = {IsAdmissible}, PublicHttpsOrigin = [REDACTED], " +
        $"BuilderValues = [REDACTED], " +
        $"Persistence = {(PersistenceIntent is null ? "[MISSING]" : "[PRESENT]")}, " +
        $"ActivationIntent = {(ActivationIntent is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Pure fail-closed alignment of disabled activation configuration surfaces.
/// </summary>
internal static class CommunityGoogleAuthenticatedRuntimeActivationAdmission
{
    internal static CommunityGoogleAuthenticatedRuntimeActivationPlan Evaluate(
        IdentityCapabilityConfiguration capability,
        CommunityIdentityPersistenceIntentConfiguration persistence,
        CommunityGoogleAuthenticatedRuntimeActivationIntent activation)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(persistence);
        ArgumentNullException.ThrowIfNull(activation);

        try
        {
            IdentityStartupGate.Validate(capability);
            if (!capability.AccountsEnabled ||
                !capability.TokenIssuanceEnabled ||
                !capability.ExternalProviderEnabled ||
                !capability.AuthorizationCallbacksEnabled ||
                capability.PublicHttpsOrigin is null ||
                capability.ProviderRegistrationReference is null ||
                capability.SigningKeyReference is null ||
                !CommunityIdentityPersistenceIntentValidator.IsValid(
                    persistence) ||
                !activation.IsConfigured ||
                activation.ProviderRegistrationReference !=
                    capability.ProviderRegistrationReference ||
                activation.SigningKeyReference !=
                    capability.SigningKeyReference ||
                activation.ConnectionReference !=
                    persistence.ConnectionReference)
            {
                return CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled;
            }

            ValidateReference(activation.RefreshHashKeyReference!);
            if (!activation.TryCreateBuilderValues(out var accessTokenOptions) ||
                accessTokenOptions is null)
            {
                return CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled;
            }

            return CommunityGoogleAuthenticatedRuntimeActivationPlan.Admit(
                capability.PublicHttpsOrigin,
                activation.ExpectedGoogleClientId!,
                accessTokenOptions,
                persistence,
                activation);
        }
        catch (ArgumentException)
        {
            return CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled;
        }
    }

    private static void ValidateReference(
        ProtectedConfigurationReference reference) =>
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = reference,
            });
}
