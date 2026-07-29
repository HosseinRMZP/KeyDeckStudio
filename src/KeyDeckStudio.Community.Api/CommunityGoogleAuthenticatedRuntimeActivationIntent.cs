using System.Globalization;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Non-secret, unconsumed intent for a future authenticated Google runtime.
/// </summary>
public sealed record CommunityGoogleAuthenticatedRuntimeActivationIntent(
    int Version,
    string? ExpectedGoogleClientId,
    Uri? AccessTokenIssuer,
    Uri? AccessTokenAudience,
    string? AccessTokenSigningKeyId,
    ProtectedConfigurationReference? ProviderRegistrationReference,
    ProtectedConfigurationReference? ConnectionReference,
    ProtectedConfigurationReference? SigningKeyReference,
    ProtectedConfigurationReference? RefreshHashKeyReference,
    TimeSpan RegistrationResolutionTimeout,
    TimeSpan TokenRequestTimeout,
    TimeSpan JwksRequestTimeout,
    TimeSpan ConnectionResolutionTimeout,
    TimeSpan KeyResolutionTimeout)
{
    /// <summary>The exact valid state when no activation intent is configured.</summary>
    public static CommunityGoogleAuthenticatedRuntimeActivationIntent Disabled
        { get; } =
        new(
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader
                .CurrentVersion,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.Zero);

    /// <summary>Whether every non-secret input needed by the final builder exists.</summary>
    public bool IsConfigured =>
        Version ==
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader
                .CurrentVersion &&
        TryCreateBuilderValues(out _) &&
        ProviderRegistrationReference is { } provider &&
        ConnectionReference is { } connection &&
        SigningKeyReference is { } signing &&
        RefreshHashKeyReference is { } refresh &&
        provider != connection &&
        provider != signing &&
        provider != refresh &&
        connection != signing &&
        connection != refresh &&
        signing != refresh &&
        IsResolutionTimeout(RegistrationResolutionTimeout) &&
        IsRequestTimeout(TokenRequestTimeout) &&
        IsRequestTimeout(JwksRequestTimeout) &&
        IsResolutionTimeout(ConnectionResolutionTimeout) &&
        IsResolutionTimeout(KeyResolutionTimeout);

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeActivationIntent)} {{ " +
        $"Configured = {IsConfigured}, References = [REDACTED], " +
        $"BuilderValues = [REDACTED], Timeouts = [BOUNDED] }}";

    internal bool TryCreateBuilderValues(
        out CommunityAccessTokenIssuanceOptions? accessTokenOptions)
    {
        accessTokenOptions = null;
        if (ExpectedGoogleClientId is null ||
            AccessTokenIssuer is null ||
            AccessTokenAudience is null ||
            AccessTokenSigningKeyId is null ||
            !CommunityGoogleProviderRegistrationPayloadValidator.IsValidClientId(
                ExpectedGoogleClientId))
        {
            return false;
        }

        try
        {
            accessTokenOptions = new CommunityAccessTokenIssuanceOptions(
                AccessTokenIssuer,
                AccessTokenAudience,
                AccessTokenSigningKeyId);
            CommunityAccessTokenIssuanceOptionsPolicy.Validate(accessTokenOptions);
            return true;
        }
        catch (ArgumentException)
        {
            accessTokenOptions = null;
            return false;
        }
    }

    private static bool IsResolutionTimeout(TimeSpan value) =>
        value >= TimeSpan.FromMilliseconds(1) &&
        value <= TimeSpan.FromMilliseconds(5000);

    private static bool IsRequestTimeout(TimeSpan value) =>
        value >= TimeSpan.FromMilliseconds(100) &&
        value <= TimeSpan.FromMilliseconds(10000);
}

/// <summary>Closed load result; invalid input always returns disabled intent.</summary>
public sealed record CommunityGoogleAuthenticatedRuntimeActivationIntentLoadResult(
    bool IsValid,
    CommunityGoogleAuthenticatedRuntimeActivationIntent Intent);

/// <summary>
/// Strictly loads future activation intent without resolving secrets or
/// constructing runtime services.
/// </summary>
public static class CommunityGoogleAuthenticatedRuntimeActivationIntentLoader
{
    private const string SectionName =
        "KeyDeckStudio:GoogleAuthenticatedRuntimeActivation";

    /// <summary>The current activation-intent schema version.</summary>
    public const int CurrentVersion = 2;

    private static readonly HashSet<string> AllowedKeys =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Version",
            "ExpectedGoogleClientId",
            "AccessTokenIssuer",
            "AccessTokenAudience",
            "AccessTokenSigningKeyId",
            "ProviderRegistrationReferenceKind",
            "ProviderRegistrationReferenceId",
            "ConnectionReferenceKind",
            "ConnectionReferenceId",
            "SigningKeyReferenceKind",
            "SigningKeyReferenceId",
            "RefreshHashKeyReferenceKind",
            "RefreshHashKeyReferenceId",
            "RegistrationResolutionTimeoutMilliseconds",
            "TokenRequestTimeoutMilliseconds",
            "JwksRequestTimeoutMilliseconds",
            "ConnectionResolutionTimeoutMilliseconds",
            "KeyResolutionTimeoutMilliseconds",
        };

    /// <summary>
    /// Loads bounded non-secret intent. The result is not consumed by the host.
    /// </summary>
    public static CommunityGoogleAuthenticatedRuntimeActivationIntentLoadResult
        Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var children = section.GetChildren().ToArray();
        if (children.Length == 0)
        {
            return Valid(
                CommunityGoogleAuthenticatedRuntimeActivationIntent.Disabled);
        }

        if (children.Any(child => !AllowedKeys.Contains(child.Key)) ||
            !string.Equals(
                section["Version"],
                CurrentVersion.ToString(CultureInfo.InvariantCulture),
                StringComparison.Ordinal) ||
            !TryReadBuilderValues(
                section["ExpectedGoogleClientId"],
                section["AccessTokenIssuer"],
                section["AccessTokenAudience"],
                section["AccessTokenSigningKeyId"],
                out var expectedGoogleClientId,
                out var accessTokenIssuer,
                out var accessTokenAudience,
                out var accessTokenSigningKeyId) ||
            !TryReadReference(
                section["ProviderRegistrationReferenceKind"],
                section["ProviderRegistrationReferenceId"],
                out var providerRegistrationReference) ||
            !TryReadReference(
                section["ConnectionReferenceKind"],
                section["ConnectionReferenceId"],
                out var connectionReference) ||
            !TryReadReference(
                section["SigningKeyReferenceKind"],
                section["SigningKeyReferenceId"],
                out var signingKeyReference) ||
            !TryReadReference(
                section["RefreshHashKeyReferenceKind"],
                section["RefreshHashKeyReferenceId"],
                out var refreshHashKeyReference) ||
            !AllDistinct(
                providerRegistrationReference,
                connectionReference,
                signingKeyReference,
                refreshHashKeyReference) ||
            !TryReadTimeout(
                section["RegistrationResolutionTimeoutMilliseconds"],
                minimumMilliseconds: 1,
                maximumMilliseconds: 5000,
                out var registrationResolutionTimeout) ||
            !TryReadTimeout(
                section["TokenRequestTimeoutMilliseconds"],
                minimumMilliseconds: 100,
                maximumMilliseconds: 10000,
                out var tokenRequestTimeout) ||
            !TryReadTimeout(
                section["JwksRequestTimeoutMilliseconds"],
                minimumMilliseconds: 100,
                maximumMilliseconds: 10000,
                out var jwksRequestTimeout) ||
            !TryReadTimeout(
                section["ConnectionResolutionTimeoutMilliseconds"],
                minimumMilliseconds: 1,
                maximumMilliseconds: 5000,
                out var connectionResolutionTimeout) ||
            !TryReadTimeout(
                section["KeyResolutionTimeoutMilliseconds"],
                minimumMilliseconds: 1,
                maximumMilliseconds: 5000,
                out var keyResolutionTimeout))
        {
            return Invalid();
        }

        return Valid(
            new CommunityGoogleAuthenticatedRuntimeActivationIntent(
                CurrentVersion,
                expectedGoogleClientId,
                accessTokenIssuer,
                accessTokenAudience,
                accessTokenSigningKeyId,
                providerRegistrationReference,
                connectionReference,
                signingKeyReference,
                refreshHashKeyReference,
                registrationResolutionTimeout,
                tokenRequestTimeout,
                jwksRequestTimeout,
                connectionResolutionTimeout,
                keyResolutionTimeout));
    }

    private static bool TryReadReference(
        string? kindValue,
        string? referenceId,
        out ProtectedConfigurationReference reference)
    {
        reference = null!;
        if (kindValue is null ||
            referenceId is null ||
            !Enum.TryParse(
                kindValue,
                ignoreCase: false,
                out ProtectedConfigurationReferenceKind kind) ||
            !Enum.IsDefined(kind))
        {
            return false;
        }

        var candidate = new ProtectedConfigurationReference(
            IdentityContractValidator.CurrentVersion,
            kind,
            referenceId);
        try
        {
            IdentityStartupGate.Validate(
                IdentityCapabilityConfiguration.Disabled with
                {
                    SigningKeyReference = candidate,
                });
            reference = candidate;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryReadBuilderValues(
        string? expectedGoogleClientId,
        string? issuerValue,
        string? audienceValue,
        string? keyId,
        out string clientId,
        out Uri issuer,
        out Uri audience,
        out string signingKeyId)
    {
        clientId = null!;
        issuer = null!;
        audience = null!;
        signingKeyId = null!;
        if (expectedGoogleClientId is null ||
            issuerValue is null ||
            audienceValue is null ||
            keyId is null ||
            !Uri.TryCreate(issuerValue, UriKind.Absolute, out var parsedIssuer) ||
            !Uri.TryCreate(audienceValue, UriKind.Absolute, out var parsedAudience))
        {
            return false;
        }

        var options = new CommunityAccessTokenIssuanceOptions(
            parsedIssuer,
            parsedAudience,
            keyId);
        try
        {
            if (!CommunityGoogleProviderRegistrationPayloadValidator
                .IsValidClientId(expectedGoogleClientId))
            {
                return false;
            }

            CommunityAccessTokenIssuanceOptionsPolicy.Validate(options);
            clientId = expectedGoogleClientId;
            issuer = parsedIssuer;
            audience = parsedAudience;
            signingKeyId = keyId;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryReadTimeout(
        string? value,
        int minimumMilliseconds,
        int maximumMilliseconds,
        out TimeSpan timeout)
    {
        timeout = TimeSpan.Zero;
        if (!int.TryParse(
                value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var milliseconds) ||
            milliseconds < minimumMilliseconds ||
            milliseconds > maximumMilliseconds)
        {
            return false;
        }

        timeout = TimeSpan.FromMilliseconds(milliseconds);
        return true;
    }

    private static bool AllDistinct(
        ProtectedConfigurationReference provider,
        ProtectedConfigurationReference connection,
        ProtectedConfigurationReference signing,
        ProtectedConfigurationReference refresh) =>
        provider != connection &&
        provider != signing &&
        provider != refresh &&
        connection != signing &&
        connection != refresh &&
        signing != refresh;

    private static
        CommunityGoogleAuthenticatedRuntimeActivationIntentLoadResult Valid(
            CommunityGoogleAuthenticatedRuntimeActivationIntent intent) =>
        new(true, intent);

    private static
        CommunityGoogleAuthenticatedRuntimeActivationIntentLoadResult Invalid() =>
        new(false, CommunityGoogleAuthenticatedRuntimeActivationIntent.Disabled);
}
