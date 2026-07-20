namespace KeyDeckStudio.Identity;

/// <summary>Validates future transactional Identity repository commands.</summary>
public static class IdentityRepositoryContractValidator
{
    /// <summary>Validates a create-or-link command and its cross-record invariants.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CreateOrLinkIdentityCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        IdentityContractValidator.Validate(value.ProposedAccount);
        AccountSessionContractValidator.Validate(value.ProposedLink);
        AccountSessionContractValidator.Validate(value.LinkRequest);
        if (value.ProposedAccount.Id != value.ProposedLink.UserAccountId ||
            value.ProposedAccount.Id != value.LinkRequest.UserAccountId ||
            !IdentityKeysMatch(value.ProposedLink.IdentityKey, value.LinkRequest.IdentityKey) ||
            value.ProposedLink.CreatedAt != value.LinkRequest.RequestedAt ||
            value.ProposedAccount.CreatedAt > value.LinkRequest.RequestedAt ||
            value.ProposedAccount.UpdatedAt > value.LinkRequest.RequestedAt)
        {
            throw new ArgumentException("Create-or-link records do not describe one atomic identity operation.", nameof(value));
        }
    }

    /// <summary>Validates a refresh-token rotation command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(RotateRefreshTokenCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.CurrentTokenId, nameof(value.CurrentTokenId));
        IdentityContractValidator.Validate(value.Successor);
        ValidateUtc(value.RotatedAt, nameof(value.RotatedAt));
    }

    /// <summary>Validates a single-session logout command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(LogoutSessionCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.SessionId, nameof(value.SessionId));
        ValidateUtc(value.LoggedOutAt, nameof(value.LoggedOutAt));
    }

    /// <summary>Validates an account-wide logout command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(LogoutAllSessionsCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateUtc(value.LoggedOutAt, nameof(value.LoggedOutAt));
    }

    private static bool IdentityKeysMatch(ExternalIdentityKey left, ExternalIdentityKey right) =>
        string.Equals(left.Issuer.OriginalString, right.Issuer.OriginalString, StringComparison.Ordinal) &&
        string.Equals(left.Subject, right.Subject, StringComparison.Ordinal);

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported repository contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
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
