namespace KeyDeckStudio.Identity;

/// <summary>Validates disabled authorization and proof-key contracts at trust boundaries.</summary>
public static class AuthorizationContractValidator
{
    private const int EncodedHashMinimumLength = 32;
    private const int EncodedHashMaximumLength = 512;
    private const int S256ChallengeLength = 43;
    private static readonly TimeSpan MaximumAuthorizationCodeLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Validates a proof-key challenge.</summary>
    /// <param name="value">The untrusted challenge.</param>
    public static void Validate(PkceChallenge value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateEnum(value.Method, nameof(value.Method));
        ValidateBase64Url(value.Value, S256ChallengeLength, S256ChallengeLength, nameof(value.Value));
    }

    /// <summary>Validates single-use authorization-code metadata.</summary>
    /// <param name="value">The untrusted record.</param>
    public static void Validate(AuthorizationCodeRecord value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateBase64Url(value.CodeHash, EncodedHashMinimumLength, EncodedHashMaximumLength, nameof(value.CodeHash));
        ValidateLoopbackRedirect(value.RedirectUri, nameof(value.RedirectUri));
        ValidateBase64Url(value.StateHash, EncodedHashMinimumLength, EncodedHashMaximumLength, nameof(value.StateHash));
        ValidateBase64Url(value.NonceHash, EncodedHashMinimumLength, EncodedHashMaximumLength, nameof(value.NonceHash));
        Validate(value.PkceChallenge);
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));

        if (value.ExpiresAt <= value.CreatedAt || value.ExpiresAt - value.CreatedAt > MaximumAuthorizationCodeLifetime)
        {
            throw new ArgumentException("Authorization code lifetime must be positive and at most ten minutes.", nameof(value));
        }

        if (value.ConsumedAt is not null)
        {
            ValidateUtc(value.ConsumedAt.Value, nameof(value.ConsumedAt));
            if (value.ConsumedAt < value.CreatedAt || value.ConsumedAt >= value.ExpiresAt)
            {
                throw new ArgumentException("Consume time must fall inside the authorization-code lifetime.", nameof(value));
            }
        }
    }

    /// <summary>Validates a pre-hashed redemption request.</summary>
    /// <param name="value">The untrusted request.</param>
    public static void Validate(AuthorizationCodeRedemption value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateBase64Url(value.CodeHash, EncodedHashMinimumLength, EncodedHashMaximumLength, nameof(value.CodeHash));
        ValidateLoopbackRedirect(value.RedirectUri, nameof(value.RedirectUri));
        ValidateBase64Url(
            value.DerivedPkceChallenge,
            S256ChallengeLength,
            S256ChallengeLength,
            nameof(value.DerivedPkceChallenge));
        ValidateUtc(value.RedeemedAt, nameof(value.RedeemedAt));
    }

    /// <summary>Validates a token-family revocation request.</summary>
    /// <param name="value">The untrusted request.</param>
    public static void Validate(TokenFamilyRevocation value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.TokenFamilyId, nameof(value.TokenFamilyId));
        ValidateEnum(value.Reason, nameof(value.Reason));
        ValidateUtc(value.OccurredAt, nameof(value.OccurredAt));
    }

    /// <summary>Compares redirect URI text exactly, without URI canonicalization.</summary>
    /// <param name="expected">The URI bound to the authorization code.</param>
    /// <param name="presented">The URI presented for redemption.</param>
    /// <returns>True only when the original absolute URI strings are identical.</returns>
    public static bool RedirectUrisMatchExactly(Uri expected, Uri presented)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(presented);
        return string.Equals(expected.OriginalString, presented.OriginalString, StringComparison.Ordinal);
    }

    /// <summary>Validates an exact loopback-IP redirect URI shape.</summary>
    /// <param name="value">The untrusted redirect URI.</param>
    public static void ValidateLoopbackRedirectUri(Uri value) =>
        ValidateLoopbackRedirect(value, nameof(value));

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported authorization contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateEnum<T>(T value, string parameterName)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Unknown enum value.");
        }
    }

    private static void ValidateBase64Url(string value, int minimum, int maximum, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length < minimum ||
            value.Length > maximum ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            throw new ArgumentException("Value must be bounded, unpadded Base64url text.", parameterName);
        }
    }

    private static void ValidateLoopbackRedirect(Uri value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.OriginalString.Length > 2048 ||
            !value.IsAbsoluteUri ||
            !string.Equals(value.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(value.UserInfo) ||
            !string.IsNullOrEmpty(value.Query) ||
            !string.IsNullOrEmpty(value.Fragment) ||
            value.IsDefaultPort ||
            value.Port < 1024 ||
            value.AbsolutePath.Length < 16 ||
            !(value.HostNameType == UriHostNameType.IPv4 && value.Host == "127.0.0.1") &&
            !(value.HostNameType == UriHostNameType.IPv6 && value.Host == "[::1]"))
        {
            throw new ArgumentException("Redirect URI must be a bounded HTTP loopback-IP URI with an explicit port and path.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be represented in UTC.", parameterName);
        }
    }
}
