using System.Collections.ObjectModel;

namespace KeyDeckStudio.Identity;

/// <summary>Allowed kinds of opaque deployment-provided configuration references.</summary>
public enum ProtectedConfigurationReferenceKind
{
    /// <summary>A reference resolved by a managed server-side secret store.</summary>
    ManagedSecretStore = 0,
    /// <summary>The name of a deployment-injected environment entry.</summary>
    DeploymentEnvironment = 1,
}

/// <summary>Reasons the future Identity composition root must remain blocked.</summary>
public enum IdentityStartupBlockedReason
{
    /// <summary>The account feature flag is disabled.</summary>
    AccountsFeatureDisabled = 0,
    /// <summary>No production repository has passed readiness checks.</summary>
    RepositoryNotReady = 1,
    /// <summary>Token issuance is independently disabled.</summary>
    TokenIssuanceDisabled = 2,
    /// <summary>No protected signing-key reference is configured.</summary>
    SigningKeyReferenceMissing = 3,
    /// <summary>The external identity provider is independently disabled.</summary>
    ExternalProviderDisabled = 4,
    /// <summary>No provider-registration reference is configured.</summary>
    ProviderRegistrationReferenceMissing = 5,
    /// <summary>Authorization callbacks are independently disabled.</summary>
    AuthorizationCallbacksDisabled = 6,
    /// <summary>No valid public HTTPS origin is configured.</summary>
    PublicHttpsOriginMissing = 7,
    /// <summary>The future Identity schema is not explicitly current.</summary>
    MigrationsNotCurrent = 8,
}

/// <summary>An opaque reference ID; it never carries the referenced secret value.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Kind">The deployment resolution mechanism.</param>
/// <param name="ReferenceId">The bounded opaque reference identifier.</param>
public sealed record ProtectedConfigurationReference(
    int Version,
    ProtectedConfigurationReferenceKind Kind,
    string ReferenceId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ProtectedConfigurationReference)} {{ Kind = {Kind}, ReferenceId = [REDACTED] }}";
}

/// <summary>Independent, non-secret capability configuration for a future Identity host.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="AccountsEnabled">Whether account endpoints may be considered.</param>
/// <param name="RepositoryReady">Whether a production repository passed its own checks.</param>
/// <param name="TokenIssuanceEnabled">Whether token issuance may be considered.</param>
/// <param name="SigningKeyReference">An opaque protected signing-key reference.</param>
/// <param name="ExternalProviderEnabled">Whether the external provider may be considered.</param>
/// <param name="ProviderRegistrationReference">An opaque provider-registration reference.</param>
/// <param name="AuthorizationCallbacksEnabled">Whether authorization callbacks may be considered.</param>
/// <param name="PublicHttpsOrigin">The future externally visible HTTPS origin.</param>
/// <param name="MigrationsCurrent">Whether production schema verification succeeded.</param>
public sealed record IdentityCapabilityConfiguration(
    int Version,
    bool AccountsEnabled,
    bool RepositoryReady,
    bool TokenIssuanceEnabled,
    ProtectedConfigurationReference? SigningKeyReference,
    bool ExternalProviderEnabled,
    ProtectedConfigurationReference? ProviderRegistrationReference,
    bool AuthorizationCallbacksEnabled,
    Uri? PublicHttpsOrigin,
    bool MigrationsCurrent)
{
    /// <summary>Gets the fail-closed default with every remote capability disabled.</summary>
    public static IdentityCapabilityConfiguration Disabled { get; } = new(
        IdentityContractValidator.CurrentVersion,
        AccountsEnabled: false,
        RepositoryReady: false,
        TokenIssuanceEnabled: false,
        SigningKeyReference: null,
        ExternalProviderEnabled: false,
        ProviderRegistrationReference: null,
        AuthorizationCallbacksEnabled: false,
        PublicHttpsOrigin: null,
        MigrationsCurrent: false);

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(IdentityCapabilityConfiguration)} {{ " +
        $"AccountsEnabled = {AccountsEnabled}, RepositoryReady = {RepositoryReady}, " +
        $"TokenIssuanceEnabled = {TokenIssuanceEnabled}, " +
        $"SigningKeyReference = {Presence(SigningKeyReference)}, " +
        $"ExternalProviderEnabled = {ExternalProviderEnabled}, " +
        $"ProviderRegistrationReference = {Presence(ProviderRegistrationReference)}, " +
        $"AuthorizationCallbacksEnabled = {AuthorizationCallbacksEnabled}, " +
        $"PublicHttpsOrigin = {Presence(PublicHttpsOrigin)}, MigrationsCurrent = {MigrationsCurrent} }}";

    private static string Presence(object? value) => value is null ? "[MISSING]" : "[PRESENT]";
}

/// <summary>The pure result of evaluating future Identity startup prerequisites.</summary>
/// <param name="IsReady">True only when no prerequisite is blocked.</param>
/// <param name="BlockedReasons">Every explicit reason startup must remain blocked.</param>
public sealed record IdentityStartupReadiness(
    bool IsReady,
    IReadOnlyList<IdentityStartupBlockedReason> BlockedReasons);

/// <summary>Fail-closed validation and readiness evaluation without hosting side effects.</summary>
public static class IdentityStartupGate
{
    /// <summary>Evaluates every prerequisite without starting a listener or resolving references.</summary>
    /// <param name="configuration">The untrusted non-secret configuration.</param>
    /// <returns>The complete blocked-reason set.</returns>
    public static IdentityStartupReadiness Evaluate(IdentityCapabilityConfiguration configuration)
    {
        Validate(configuration);
        var reasons = new List<IdentityStartupBlockedReason>();
        AddWhen(!configuration.AccountsEnabled, IdentityStartupBlockedReason.AccountsFeatureDisabled, reasons);
        AddWhen(!configuration.RepositoryReady, IdentityStartupBlockedReason.RepositoryNotReady, reasons);
        AddWhen(!configuration.TokenIssuanceEnabled, IdentityStartupBlockedReason.TokenIssuanceDisabled, reasons);
        AddWhen(configuration.SigningKeyReference is null, IdentityStartupBlockedReason.SigningKeyReferenceMissing, reasons);
        AddWhen(!configuration.ExternalProviderEnabled, IdentityStartupBlockedReason.ExternalProviderDisabled, reasons);
        AddWhen(
            configuration.ProviderRegistrationReference is null,
            IdentityStartupBlockedReason.ProviderRegistrationReferenceMissing,
            reasons);
        AddWhen(
            !configuration.AuthorizationCallbacksEnabled,
            IdentityStartupBlockedReason.AuthorizationCallbacksDisabled,
            reasons);
        AddWhen(configuration.PublicHttpsOrigin is null, IdentityStartupBlockedReason.PublicHttpsOriginMissing, reasons);
        AddWhen(!configuration.MigrationsCurrent, IdentityStartupBlockedReason.MigrationsNotCurrent, reasons);

        var blocked = new ReadOnlyCollection<IdentityStartupBlockedReason>(reasons);
        return new IdentityStartupReadiness(blocked.Count == 0, blocked);
    }

    /// <summary>Validates configuration shape without resolving any external resource.</summary>
    /// <param name="configuration">The untrusted configuration.</param>
    public static void Validate(IdentityCapabilityConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ValidateVersion(configuration.Version);
        ValidateOptionalReference(configuration.SigningKeyReference);
        ValidateOptionalReference(configuration.ProviderRegistrationReference);
        if (configuration.PublicHttpsOrigin is not null)
        {
            ValidatePublicOrigin(configuration.PublicHttpsOrigin);
        }
    }

    private static void ValidateOptionalReference(ProtectedConfigurationReference? reference)
    {
        if (reference is null)
        {
            return;
        }

        ValidateVersion(reference.Version);
        if (!Enum.IsDefined(reference.Kind) ||
            string.IsNullOrWhiteSpace(reference.ReferenceId) ||
            reference.ReferenceId.Length is < 3 or > 128 ||
            reference.ReferenceId.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '.' and not '_' and not '-' and not ':' and not '/'))
        {
            throw new ArgumentException("Protected configuration reference is invalid.", nameof(reference));
        }
    }

    private static void ValidatePublicOrigin(Uri origin)
    {
        if (!origin.IsAbsoluteUri ||
            origin.OriginalString.Length > 512 ||
            !string.Equals(origin.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(origin.UserInfo) ||
            !string.IsNullOrEmpty(origin.Query) ||
            !string.IsNullOrEmpty(origin.Fragment) ||
            origin.AbsolutePath != "/" ||
            origin.IsLoopback)
        {
            throw new ArgumentException("Public origin must be a bounded non-loopback HTTPS origin without path, query, or fragment.", nameof(origin));
        }
    }

    private static void AddWhen(
        bool condition,
        IdentityStartupBlockedReason reason,
        List<IdentityStartupBlockedReason> reasons)
    {
        if (condition)
        {
            reasons.Add(reason);
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported startup configuration version.");
        }
    }
}
