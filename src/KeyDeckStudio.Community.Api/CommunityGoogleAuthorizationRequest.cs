using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Exact sensitive inputs for one future Google OpenID authorization attempt.
/// </summary>
/// <param name="Version">The contract version.</param>
/// <param name="PublicOrigin">The configured non-loopback HTTPS backend origin.</param>
/// <param name="ClientId">The non-secret Google OAuth client ID.</param>
/// <param name="State">The 256-bit unpadded base64url CSRF value.</param>
/// <param name="Nonce">The 256-bit unpadded base64url OpenID replay value.</param>
/// <param name="PkceChallenge">The exact S256 provider proof-key challenge.</param>
public sealed record CommunityGoogleAuthorizationAttempt(
    int Version,
    Uri PublicOrigin,
    string ClientId,
    string State,
    string Nonce,
    PkceChallenge PkceChallenge)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationAttempt)} {{ Version = {Version}, " +
        $"PublicOrigin = [REDACTED], ClientId = [REDACTED], State = [REDACTED], " +
        $"Nonce = [REDACTED], PkceChallenge = [REDACTED] }}";
}

/// <summary>Redacted result containing one canonical authorization URI.</summary>
public sealed record CommunityGoogleAuthorizationRequestResult(
    bool IsValid,
    Uri? AuthorizationUri)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationRequestResult)} {{ IsValid = {IsValid}, " +
        $"AuthorizationUri = {(AuthorizationUri is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Pure canonical Google authorization-URI builder with no network behavior.
/// </summary>
public static class CommunityGoogleAuthorizationRequestBuilder
{
    /// <summary>The one reviewed Google OpenID authorization endpoint.</summary>
    public static readonly Uri AuthorizationEndpoint =
        new("https://accounts.google.com/o/oauth2/v2/auth");

    /// <summary>The future backend callback path; no route is currently registered.</summary>
    public const string CallbackPath = "/identity/google/callback";

    private const int RandomValueLength = 43;

    /// <summary>Validates and builds one exact authorization URI.</summary>
    public static CommunityGoogleAuthorizationRequestResult Build(
        CommunityGoogleAuthorizationAttempt attempt)
    {
        try
        {
            Validate(attempt);
        }
        catch (ArgumentException)
        {
            return new CommunityGoogleAuthorizationRequestResult(false, null);
        }

        var redirectUri = new Uri(attempt.PublicOrigin, CallbackPath);
        var parameters = new[]
        {
            Pair("client_id", attempt.ClientId),
            Pair("redirect_uri", redirectUri.AbsoluteUri),
            Pair("response_type", "code"),
            Pair("scope", "openid email profile"),
            Pair("state", attempt.State),
            Pair("nonce", attempt.Nonce),
            Pair("code_challenge", attempt.PkceChallenge.Value),
            Pair("code_challenge_method", "S256"),
        };
        var builder = new UriBuilder(AuthorizationEndpoint)
        {
            Query = string.Join('&', parameters),
        };
        return new CommunityGoogleAuthorizationRequestResult(true, builder.Uri);
    }

    /// <summary>Validates one authorization attempt without exposing its values.</summary>
    public static void Validate(CommunityGoogleAuthorizationAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (attempt.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(attempt),
                "Unsupported Google authorization-attempt version.");
        }

        var originConfiguration = IdentityCapabilityConfiguration.Disabled with
        {
            PublicHttpsOrigin = attempt.PublicOrigin,
        };
        IdentityStartupGate.Validate(originConfiguration);

        if (!CommunityGoogleProviderRegistrationPayloadValidator.IsValidClientId(attempt.ClientId))
        {
            throw new ArgumentException("Google client ID is invalid.", nameof(attempt));
        }

        ValidateRandomValue(attempt.State, nameof(attempt.State));
        ValidateRandomValue(attempt.Nonce, nameof(attempt.Nonce));
        if (string.Equals(attempt.State, attempt.Nonce, StringComparison.Ordinal))
        {
            throw new ArgumentException("State and nonce must be independently generated.", nameof(attempt));
        }

        AuthorizationContractValidator.Validate(attempt.PkceChallenge);
        if (attempt.PkceChallenge.Method != PkceChallengeMethod.S256)
        {
            throw new ArgumentException("Only PKCE S256 is permitted.", nameof(attempt));
        }
    }

    private static void ValidateRandomValue(string value, string parameterName)
    {
        if (string.IsNullOrEmpty(value) ||
            value.Length != RandomValueLength ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_') ||
            !HasCanonical256BitEncoding(value))
        {
            throw new ArgumentException(
                "Value must be one 256-bit unpadded base64url encoding.",
                parameterName);
        }
    }

    private static bool HasCanonical256BitEncoding(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/') + "=";
        Span<byte> decoded = stackalloc byte[32];
        if (!Convert.TryFromBase64String(padded, decoded, out var written) ||
            written != decoded.Length)
        {
            return false;
        }

        var canonical = Convert.ToBase64String(decoded)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        return string.Equals(canonical, value, StringComparison.Ordinal);
    }

    private static string Pair(string name, string value) =>
        $"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}";
}
