namespace KeyDeckStudio.Identity;

/// <summary>Validates disabled account-linking and session-lifecycle contracts.</summary>
public static class AccountSessionContractValidator
{
    /// <summary>The maximum age accepted as recent authentication.</summary>
    public static readonly TimeSpan RecentAuthenticationWindow = TimeSpan.FromMinutes(10);

    /// <summary>Validates an external issuer/subject key.</summary>
    /// <param name="value">The untrusted key.</param>
    public static void Validate(ExternalIdentityKey value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ArgumentNullException.ThrowIfNull(value.Issuer);
        if (!value.Issuer.IsAbsoluteUri ||
            value.Issuer.OriginalString.Length > 512 ||
            !string.Equals(value.Issuer.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(value.Issuer.UserInfo) ||
            !string.IsNullOrEmpty(value.Issuer.Query) ||
            !string.IsNullOrEmpty(value.Issuer.Fragment))
        {
            throw new ArgumentException("Issuer must be a bounded absolute HTTPS URI without user info, query, or fragment.", nameof(value));
        }

        ValidateText(value.Subject, 1, 256, nameof(value.Subject));
        if (value.Subject.Any(char.IsControl))
        {
            throw new ArgumentException("Provider subject cannot contain control characters.", nameof(value));
        }
    }

    /// <summary>Validates an identity link.</summary>
    /// <param name="value">The untrusted link.</param>
    public static void Validate(AccountIdentityLink value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        Validate(value.IdentityKey);
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
    }

    /// <summary>Validates an account-link request.</summary>
    /// <param name="value">The untrusted request.</param>
    public static void Validate(AccountLinkRequest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        Validate(value.IdentityKey);
        ValidateAuthenticationTimeline(value.AuthenticatedAt, value.RequestedAt);
    }

    /// <summary>Validates an account-unlink request.</summary>
    /// <param name="value">The untrusted request.</param>
    public static void Validate(AccountUnlinkRequest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.IdentityLinkId, nameof(value.IdentityLinkId));
        ValidateAuthenticationTimeline(value.AuthenticatedAt, value.RequestedAt);
    }

    /// <summary>Validates account security state.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(AccountSecurityState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.SecurityVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Security version cannot be negative.");
        }

        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
    }

    /// <summary>Returns whether authentication is recent enough for a sensitive operation.</summary>
    /// <param name="authenticatedAt">The validated authentication time.</param>
    /// <param name="requestedAt">The validated operation time.</param>
    /// <returns>True when the age is within the configured window.</returns>
    public static bool IsRecentlyAuthenticated(DateTimeOffset authenticatedAt, DateTimeOffset requestedAt)
    {
        ValidateAuthenticationTimeline(authenticatedAt, requestedAt);
        return requestedAt - authenticatedAt <= RecentAuthenticationWindow;
    }

    private static void ValidateAuthenticationTimeline(DateTimeOffset authenticatedAt, DateTimeOffset requestedAt)
    {
        ValidateUtc(authenticatedAt, nameof(authenticatedAt));
        ValidateUtc(requestedAt, nameof(requestedAt));
        if (authenticatedAt > requestedAt)
        {
            throw new ArgumentException("Authentication time cannot be after the operation time.", nameof(authenticatedAt));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported account/session contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateText(string value, int minimum, int maximum, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length < minimum || value.Length > maximum)
        {
            throw new ArgumentException($"Text must contain {minimum} to {maximum} characters.", parameterName);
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
