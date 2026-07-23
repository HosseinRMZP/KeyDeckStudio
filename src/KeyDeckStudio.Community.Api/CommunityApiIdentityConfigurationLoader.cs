using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.Community.Api;

/// <summary>The closed result of loading non-secret Identity host configuration.</summary>
/// <param name="IsValid">Whether every provided value passed strict validation.</param>
/// <param name="Configuration">A validated configuration, or the disabled default.</param>
public sealed record CommunityApiIdentityConfigurationLoadResult(
    bool IsValid,
    IdentityCapabilityConfiguration Configuration);

/// <summary>Loads only the bounded, non-secret Identity capability configuration surface.</summary>
public static class CommunityApiIdentityConfigurationLoader
{
    private const string SectionName = "KeyDeckStudio:Identity";

    private static readonly HashSet<string> AllowedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Version",
        "AccountsEnabled",
        "TokenIssuanceEnabled",
        "ExternalProviderEnabled",
        "AuthorizationCallbacksEnabled",
        "SigningKeyReferenceKind",
        "SigningKeyReferenceId",
        "ProviderRegistrationReferenceKind",
        "ProviderRegistrationReferenceId",
        "PublicHttpsOrigin",
    };

    /// <summary>
    /// Loads the final provider-precedence values without resolving references or accepting runtime readiness claims.
    /// </summary>
    /// <param name="configuration">The untrusted host configuration.</param>
    /// <returns>A validated closed result. Invalid input returns the disabled default.</returns>
    public static CommunityApiIdentityConfigurationLoadResult Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var children = section.GetChildren().ToArray();
        if (children.Length == 0)
        {
            return Valid(IdentityCapabilityConfiguration.Disabled);
        }

        if (children.Any(child => !AllowedKeys.Contains(child.Key)) ||
            !TryReadVersion(section["Version"], out var version) ||
            !TryReadOptionalBoolean(section["AccountsEnabled"], out var accountsEnabled) ||
            !TryReadOptionalBoolean(section["TokenIssuanceEnabled"], out var tokenIssuanceEnabled) ||
            !TryReadOptionalBoolean(section["ExternalProviderEnabled"], out var externalProviderEnabled) ||
            !TryReadOptionalBoolean(
                section["AuthorizationCallbacksEnabled"],
                out var authorizationCallbacksEnabled) ||
            !TryReadReference(
                section["SigningKeyReferenceKind"],
                section["SigningKeyReferenceId"],
                version,
                out var signingKeyReference) ||
            !TryReadReference(
                section["ProviderRegistrationReferenceKind"],
                section["ProviderRegistrationReferenceId"],
                version,
                out var providerRegistrationReference) ||
            !TryReadOptionalOrigin(section["PublicHttpsOrigin"], out var publicHttpsOrigin))
        {
            return Invalid();
        }

        var loaded = new IdentityCapabilityConfiguration(
            version,
            accountsEnabled,
            RepositoryReady: false,
            tokenIssuanceEnabled,
            signingKeyReference,
            externalProviderEnabled,
            providerRegistrationReference,
            authorizationCallbacksEnabled,
            publicHttpsOrigin,
            MigrationsCurrent: false);

        try
        {
            IdentityStartupGate.Validate(loaded);
            return Valid(loaded);
        }
        catch (ArgumentException)
        {
            return Invalid();
        }
    }

    private static bool TryReadVersion(string? value, out int version)
    {
        version = IdentityContractValidator.CurrentVersion;
        return string.Equals(
            value,
            IdentityContractValidator.CurrentVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    private static bool TryReadOptionalBoolean(string? value, out bool result)
    {
        if (value is null)
        {
            result = false;
            return true;
        }

        if (string.Equals(value, bool.TrueString, StringComparison.OrdinalIgnoreCase))
        {
            result = true;
            return true;
        }

        if (string.Equals(value, bool.FalseString, StringComparison.OrdinalIgnoreCase))
        {
            result = false;
            return true;
        }

        result = false;
        return false;
    }

    private static bool TryReadReference(
        string? kindValue,
        string? referenceId,
        int version,
        out ProtectedConfigurationReference? reference)
    {
        reference = null;
        if (kindValue is null && referenceId is null)
        {
            return true;
        }

        if (kindValue is null ||
            referenceId is null ||
            !Enum.TryParse<ProtectedConfigurationReferenceKind>(
                kindValue,
                ignoreCase: false,
                out var kind) ||
            !Enum.IsDefined(kind))
        {
            return false;
        }

        reference = new ProtectedConfigurationReference(version, kind, referenceId);
        return true;
    }

    private static bool TryReadOptionalOrigin(string? value, out Uri? origin)
    {
        origin = null;
        return value is null || Uri.TryCreate(value, UriKind.Absolute, out origin);
    }

    private static CommunityApiIdentityConfigurationLoadResult Valid(
        IdentityCapabilityConfiguration configuration) =>
        new(true, configuration);

    private static CommunityApiIdentityConfigurationLoadResult Invalid() =>
        new(false, IdentityCapabilityConfiguration.Disabled);
}
