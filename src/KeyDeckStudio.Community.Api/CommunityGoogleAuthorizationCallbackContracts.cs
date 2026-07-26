using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed Google callback errors admitted by the transport boundary.</summary>
public enum CommunityGoogleAuthorizationError
{
    AccessDenied = 0,
    ServerError = 1,
    TemporarilyUnavailable = 2,
}

/// <summary>Generic callback outcome safe for a public response.</summary>
public enum CommunityGoogleCallbackPublicStatus
{
    Continue = 0,
    Cancelled = 1,
    Failed = 2,
}

/// <summary>Closed outcomes from provider code exchange and ID-token verification.</summary>
public enum CommunityGoogleCodeExchangeStatus
{
    Verified = 0,
    Rejected = 1,
    Unavailable = 2,
}

/// <summary>
/// Exact normalized Google callback containing either code or error, never both.
/// </summary>
/// <param name="Version">The contract version.</param>
/// <param name="AuthorizationAttemptId">The opaque server-side attempt ID.</param>
/// <param name="State">The returned canonical 256-bit state value.</param>
/// <param name="AuthorizationCode">The bounded one-use code on success.</param>
/// <param name="Error">The closed provider error on failure.</param>
public sealed record CommunityGoogleAuthorizationCallback(
    int Version,
    Guid AuthorizationAttemptId,
    string State,
    string? AuthorizationCode,
    CommunityGoogleAuthorizationError? Error)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationCallback)} {{ Version = {Version}, " +
        $"AuthorizationAttemptId = [REDACTED], State = [REDACTED], " +
        $"AuthorizationCode = {(AuthorizationCode is null ? "[MISSING]" : "[REDACTED]")}, " +
        $"Error = {(Error is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Borrowed secret inputs for one provider exchange; the caller retains disposal ownership.
/// </summary>
/// <param name="Version">The contract version.</param>
/// <param name="ConsumedAttempt">The exact successfully consumed provider attempt.</param>
/// <param name="AuthorizationCode">The owned bounded code buffer.</param>
/// <param name="ProviderPkceVerifier">The owned verifier buffer taken from transient storage.</param>
public sealed record CommunityGoogleAuthorizationCodeExchangeRequest(
    int Version,
    ProviderAuthorizationAttemptState ConsumedAttempt,
    ProtectedConfigurationSecret AuthorizationCode,
    ProtectedConfigurationSecret ProviderPkceVerifier)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationCodeExchangeRequest)} {{ Version = {Version}, " +
        $"ConsumedAttempt = [REDACTED], AuthorizationCode = [REDACTED], " +
        $"ProviderPkceVerifier = [REDACTED] }}";
}

/// <summary>Redacted provider-exchange result that can expose only verified identity.</summary>
public sealed record CommunityGoogleAuthorizationCodeExchangeResult(
    CommunityGoogleCodeExchangeStatus Status,
    ExternalIdentityKey? VerifiedIdentity)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationCodeExchangeResult)} {{ Status = {Status}, " +
        $"VerifiedIdentity = {(VerifiedIdentity is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Unregistered port that must exchange the code and fully verify the Google ID token.
/// Provider access, refresh and ID tokens must never be returned.
/// </summary>
public interface ICommunityGoogleAuthorizationCodeExchange
{
    ValueTask<CommunityGoogleAuthorizationCodeExchangeResult> ExchangeAndVerifyAsync(
        CommunityGoogleAuthorizationCodeExchangeRequest request,
        CancellationToken cancellationToken);
}

/// <summary>Strict callback and exchange-contract validation with generic public mapping.</summary>
public static class CommunityGoogleAuthorizationCallbackPolicy
{
    private delegate void SecretValidator(ReadOnlySpan<byte> value);

    /// <summary>The canonical issuer retained after Google ID-token verification.</summary>
    public static readonly Uri CanonicalGoogleIssuer =
        new("https://accounts.google.com");

    /// <summary>Validates one normalized callback.</summary>
    public static void Validate(CommunityGoogleAuthorizationCallback value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.AuthorizationAttemptId, nameof(value.AuthorizationAttemptId));
        ValidateCorrelation(value.State, nameof(value.State));

        var hasCode = value.AuthorizationCode is not null;
        var hasError = value.Error is not null;
        if (hasCode == hasError)
        {
            throw new ArgumentException(
                "Callback must contain exactly one authorization code or error.",
                nameof(value));
        }

        if (hasCode)
        {
            ValidateAuthorizationCode(value.AuthorizationCode!);
        }
        else if (!Enum.IsDefined(value.Error!.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Unknown Google callback error.");
        }
    }

    /// <summary>Maps a validated callback to one generic public outcome.</summary>
    public static CommunityGoogleCallbackPublicStatus MapPublicStatus(
        CommunityGoogleAuthorizationCallback value)
    {
        Validate(value);
        if (value.AuthorizationCode is not null)
        {
            return CommunityGoogleCallbackPublicStatus.Continue;
        }

        return value.Error == CommunityGoogleAuthorizationError.AccessDenied
            ? CommunityGoogleCallbackPublicStatus.Cancelled
            : CommunityGoogleCallbackPublicStatus.Failed;
    }

    /// <summary>Validates borrowed exchange inputs without retaining temporary copies.</summary>
    public static void Validate(CommunityGoogleAuthorizationCodeExchangeRequest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ProviderAuthorizationAttemptPolicy.Validate(value.ConsumedAttempt);
        if (value.ConsumedAttempt.Provider != ExternalAuthorizationProvider.Google ||
            value.ConsumedAttempt.ConsumedAt is null)
        {
            throw new ArgumentException(
                "Exchange requires one consumed Google authorization attempt.",
                nameof(value));
        }

        ValidateSecret(value.AuthorizationCode, ValidateAuthorizationCodeBytes);
        ValidateSecret(value.ProviderPkceVerifier, ValidatePkceVerifierBytes);
    }

    /// <summary>Validates that a result contains identity only on verified success.</summary>
    public static void Validate(CommunityGoogleAuthorizationCodeExchangeResult value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(value.Status))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Unknown exchange status.");
        }

        var mustHaveIdentity = value.Status == CommunityGoogleCodeExchangeStatus.Verified;
        if (mustHaveIdentity != (value.VerifiedIdentity is not null))
        {
            throw new ArgumentException(
                "Only verified exchange success may contain identity.",
                nameof(value));
        }

        if (value.VerifiedIdentity is not null)
        {
            AccountSessionContractValidator.Validate(value.VerifiedIdentity);
            if (!string.Equals(
                    value.VerifiedIdentity.Issuer.AbsoluteUri,
                    CanonicalGoogleIssuer.AbsoluteUri,
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Verified Google identity must use the canonical issuer.",
                    nameof(value));
            }
        }
    }

    private static void ValidateSecret(
        ProtectedConfigurationSecret secret,
        SecretValidator validator)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.IsDisposed)
        {
            throw new ArgumentException("Borrowed secret is unavailable.", nameof(secret));
        }

        var temporary = new byte[secret.Length];
        try
        {
            secret.CopyTo(temporary);
            validator(temporary);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    private static void ValidateAuthorizationCode(string value)
    {
        if (value.Length is < 1 or > 2048 ||
            value.Any(character => character is < '\x21' or > '\x7e'))
        {
            throw new ArgumentException("Authorization code is invalid.", nameof(value));
        }
    }

    private static void ValidateAuthorizationCodeBytes(ReadOnlySpan<byte> value)
    {
        if (value.Length is < 1 or > 2048)
        {
            throw new ArgumentException("Authorization code is invalid.", nameof(value));
        }

        foreach (var character in value)
        {
            if (character is < 0x21 or > 0x7e)
            {
                throw new ArgumentException("Authorization code is invalid.", nameof(value));
            }
        }
    }

    private static void ValidatePkceVerifierBytes(ReadOnlySpan<byte> value)
    {
        if (value.Length is < 43 or > 128)
        {
            throw new ArgumentException("Provider PKCE verifier is invalid.", nameof(value));
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit((char)character) &&
                character is not (byte)'-' and not (byte)'.' and not (byte)'_' and not (byte)'~')
            {
                throw new ArgumentException("Provider PKCE verifier is invalid.", nameof(value));
            }
        }
    }

    private static void ValidateCorrelation(string value, string parameterName)
    {
        if (string.IsNullOrEmpty(value) ||
            value.Length != 43 ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_') ||
            !HasCanonical256BitEncoding(value))
        {
            throw new ArgumentException(
                "Correlation value must be canonical 256-bit base64url.",
                parameterName);
        }
    }

    private static bool HasCanonical256BitEncoding(string value)
    {
        Span<byte> decoded = stackalloc byte[32];
        var padded = value.Replace('-', '+').Replace('_', '/') + "=";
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

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(version),
                version,
                "Unsupported Google callback contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }
}
