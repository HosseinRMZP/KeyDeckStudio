namespace KeyDeckStudio.Identity;

/// <summary>The closed outcome of validating an access-token envelope.</summary>
public enum AccessTokenEnvelopeValidationStatus
{
    /// <summary>The envelope is valid for the supplied context.</summary>
    Valid = 0,
    /// <summary>The envelope itself violates the fixed contract.</summary>
    InvalidEnvelope = 1,
    /// <summary>The issuer is not the exact expected issuer.</summary>
    WrongIssuer = 2,
    /// <summary>The audience is not the exact expected audience.</summary>
    WrongAudience = 3,
    /// <summary>The signing-key ID is not the exact accepted key ID.</summary>
    WrongKey = 4,
    /// <summary>The token is not valid yet.</summary>
    NotYetValid = 5,
    /// <summary>The token has expired.</summary>
    Expired = 6,
    /// <summary>The account security version no longer matches.</summary>
    SecurityVersionMismatch = 7,
}

/// <summary>
/// Exact claims and protected-header identity for one future short-lived access token.
/// </summary>
/// <param name="Version">The schema version.</param>
/// <param name="Issuer">The exact absolute HTTPS issuer.</param>
/// <param name="Audience">The exact absolute HTTPS audience.</param>
/// <param name="Subject">The opaque account ID.</param>
/// <param name="SessionId">The opaque authenticated session ID.</param>
/// <param name="SecurityVersion">The account-wide invalidation version.</param>
/// <param name="TokenId">The opaque unique token ID.</param>
/// <param name="IssuedAt">The UTC issuance time.</param>
/// <param name="NotBefore">The UTC lower validity boundary.</param>
/// <param name="ExpiresAt">The exclusive UTC upper validity boundary.</param>
/// <param name="KeyId">The bounded non-secret signing-key ID.</param>
public sealed record AccessTokenEnvelope(
    int Version,
    Uri Issuer,
    Uri Audience,
    Guid Subject,
    Guid SessionId,
    long SecurityVersion,
    Guid TokenId,
    DateTimeOffset IssuedAt,
    DateTimeOffset NotBefore,
    DateTimeOffset ExpiresAt,
    string KeyId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccessTokenEnvelope)} {{ Version = {Version}, Issuer = [REDACTED], " +
        $"Audience = [REDACTED], Subject = [REDACTED], SessionId = [REDACTED], " +
        $"SecurityVersion = [REDACTED], TokenId = [REDACTED], " +
        $"IssuedAt = {IssuedAt:O}, NotBefore = {NotBefore:O}, ExpiresAt = {ExpiresAt:O}, " +
        $"KeyId = [REDACTED] }}";
}

/// <summary>Exact server-side facts required to accept an access token.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="ExpectedIssuer">The exact configured issuer.</param>
/// <param name="ExpectedAudience">The exact configured audience.</param>
/// <param name="AcceptedKeyId">The one currently accepted signing-key ID.</param>
/// <param name="CurrentSecurityVersion">The current account-wide invalidation version.</param>
/// <param name="EvaluatedAt">The UTC evaluation time.</param>
public sealed record AccessTokenValidationContext(
    int Version,
    Uri ExpectedIssuer,
    Uri ExpectedAudience,
    string AcceptedKeyId,
    long CurrentSecurityVersion,
    DateTimeOffset EvaluatedAt);

/// <summary>Closed access-token envelope validation with no token serialization.</summary>
public static class AccessTokenEnvelopePolicy
{
    /// <summary>The longest permitted access-token lifetime.</summary>
    public static readonly TimeSpan MaximumLifetime = TimeSpan.FromMinutes(15);

    /// <summary>The largest permitted issuance backdating interval.</summary>
    public static readonly TimeSpan MaximumNotBeforeBackdating = TimeSpan.FromSeconds(30);

    /// <summary>Validates the intrinsic token-envelope contract.</summary>
    public static void Validate(AccessTokenEnvelope value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateEndpoint(value.Issuer, nameof(value.Issuer));
        ValidateEndpoint(value.Audience, nameof(value.Audience));
        ValidateId(value.Subject, nameof(value.Subject));
        ValidateId(value.SessionId, nameof(value.SessionId));
        ValidateId(value.TokenId, nameof(value.TokenId));
        ValidateSecurityVersion(value.SecurityVersion, nameof(value.SecurityVersion));
        ValidateUtc(value.IssuedAt, nameof(value.IssuedAt));
        ValidateUtc(value.NotBefore, nameof(value.NotBefore));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        ValidateKeyId(value.KeyId, nameof(value.KeyId));

        if (value.NotBefore > value.IssuedAt ||
            value.IssuedAt - value.NotBefore > MaximumNotBeforeBackdating)
        {
            throw new ArgumentException(
                "Not-before must be no later than issuance and at most 30 seconds earlier.",
                nameof(value));
        }

        if (value.ExpiresAt <= value.IssuedAt ||
            value.ExpiresAt - value.IssuedAt > MaximumLifetime)
        {
            throw new ArgumentException(
                "Expiry must be after issuance and within the maximum access-token lifetime.",
                nameof(value));
        }
    }

    /// <summary>Validates the server-side comparison context.</summary>
    public static void Validate(AccessTokenValidationContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateEndpoint(value.ExpectedIssuer, nameof(value.ExpectedIssuer));
        ValidateEndpoint(value.ExpectedAudience, nameof(value.ExpectedAudience));
        ValidateKeyId(value.AcceptedKeyId, nameof(value.AcceptedKeyId));
        ValidateSecurityVersion(value.CurrentSecurityVersion, nameof(value.CurrentSecurityVersion));
        ValidateUtcInstant(value.EvaluatedAt, nameof(value.EvaluatedAt));
    }

    /// <summary>Evaluates a structurally valid envelope against exact current server facts.</summary>
    public static AccessTokenEnvelopeValidationStatus Evaluate(
        AccessTokenEnvelope envelope,
        AccessTokenValidationContext context)
    {
        try
        {
            Validate(envelope);
            Validate(context);
        }
        catch (ArgumentException)
        {
            return AccessTokenEnvelopeValidationStatus.InvalidEnvelope;
        }

        if (!EndpointEquals(envelope.Issuer, context.ExpectedIssuer))
        {
            return AccessTokenEnvelopeValidationStatus.WrongIssuer;
        }

        if (!EndpointEquals(envelope.Audience, context.ExpectedAudience))
        {
            return AccessTokenEnvelopeValidationStatus.WrongAudience;
        }

        if (!string.Equals(envelope.KeyId, context.AcceptedKeyId, StringComparison.Ordinal))
        {
            return AccessTokenEnvelopeValidationStatus.WrongKey;
        }

        if (context.EvaluatedAt < envelope.NotBefore)
        {
            return AccessTokenEnvelopeValidationStatus.NotYetValid;
        }

        if (context.EvaluatedAt >= envelope.ExpiresAt)
        {
            return AccessTokenEnvelopeValidationStatus.Expired;
        }

        return envelope.SecurityVersion == context.CurrentSecurityVersion
            ? AccessTokenEnvelopeValidationStatus.Valid
            : AccessTokenEnvelopeValidationStatus.SecurityVersionMismatch;
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported access-token contract version.");
        }
    }

    private static void ValidateEndpoint(Uri value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value, parameterName);
        if (!value.IsAbsoluteUri ||
            value.OriginalString.Length > 512 ||
            !string.Equals(value.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(value.UserInfo) ||
            !string.IsNullOrEmpty(value.Query) ||
            !string.IsNullOrEmpty(value.Fragment))
        {
            throw new ArgumentException(
                "Endpoint must be a bounded absolute HTTPS URI without user info, query, or fragment.",
                parameterName);
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateSecurityVersion(long value, string parameterName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Security version cannot be negative.");
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero ||
            value.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            throw new ArgumentException(
                "Timestamp must be represented in UTC with whole-second precision.",
                parameterName);
        }
    }

    private static void ValidateUtcInstant(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be represented in UTC.", parameterName);
        }
    }

    private static void ValidateKeyId(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length is < 8 or > 64 ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_'))
        {
            throw new ArgumentException(
                "Key ID must contain 8 to 64 ASCII letters, digits, hyphens, or underscores.",
                parameterName);
        }
    }

    private static bool EndpointEquals(Uri left, Uri right) =>
        string.Equals(left.AbsoluteUri, right.AbsoluteUri, StringComparison.Ordinal);
}
