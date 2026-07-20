namespace KeyDeckStudio.Identity;

/// <summary>Account lifecycle states owned by the future Community backend.</summary>
public enum UserAccountStatus
{
    /// <summary>The account may authenticate.</summary>
    Active = 0,
    /// <summary>The account is temporarily blocked by a security or moderation decision.</summary>
    Suspended = 1,
    /// <summary>A resumable deletion workflow has started.</summary>
    DeletionPending = 2,
    /// <summary>The account is no longer usable.</summary>
    Deleted = 3,
}

/// <summary>Visibility of a future creator profile.</summary>
public enum CreatorProfileVisibility
{
    /// <summary>Visible only to its owner.</summary>
    Private = 0,
    /// <summary>Eligible for public display after future policy gates pass.</summary>
    Public = 1,
}

/// <summary>A versioned future Community account.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Id">The opaque account ID.</param>
/// <param name="Status">The account lifecycle state.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record UserAccount(
    int Version,
    Guid Id,
    UserAccountStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>A provider subject linked to an account without storing provider tokens.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Id">The opaque identity-link ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="Provider">The stable provider name.</param>
/// <param name="ProviderSubject">The provider's stable subject, not an email address.</param>
/// <param name="CreatedAt">The UTC link-creation time.</param>
public sealed record ExternalIdentity(
    int Version,
    Guid Id,
    Guid UserAccountId,
    string Provider,
    string ProviderSubject,
    DateTimeOffset CreatedAt);

/// <summary>A safe public-link entry for a future creator profile.</summary>
/// <param name="Label">A short user-facing label.</param>
/// <param name="Url">An absolute HTTPS URL.</param>
public sealed record CreatorSocialLink(string Label, Uri Url);

/// <summary>A creator-facing profile kept separate from local automation profiles.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="Username">The normalized public username.</param>
/// <param name="DisplayName">The user-facing display name.</param>
/// <param name="Bio">Optional plain-text biography.</param>
/// <param name="CountryCode">Optional ISO-style two-letter country code.</param>
/// <param name="PreferredLanguage">The preferred language tag.</param>
/// <param name="Visibility">The profile visibility.</param>
/// <param name="SocialLinks">Validated HTTPS links.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record CreatorProfile(
    int Version,
    Guid UserAccountId,
    string Username,
    string DisplayName,
    string? Bio,
    string? CountryCode,
    string PreferredLanguage,
    CreatorProfileVisibility Visibility,
    IReadOnlyList<CreatorSocialLink> SocialLinks,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Minimal metadata for a future authenticated desktop session.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Id">The opaque session ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="TokenFamilyId">The rotating refresh-token family ID.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="ExpiresAt">The UTC absolute expiry.</param>
/// <param name="RevokedAt">The optional UTC revocation time.</param>
public sealed record UserSession(
    int Version,
    Guid Id,
    Guid UserAccountId,
    Guid TokenFamilyId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt);

/// <summary>Server-side refresh-token metadata containing a hash, never a plaintext token.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Id">The opaque token-record ID.</param>
/// <param name="SessionId">The owning session ID.</param>
/// <param name="TokenFamilyId">The rotation-family ID.</param>
/// <param name="TokenHash">A keyed encoded token hash.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="ExpiresAt">The UTC expiry.</param>
/// <param name="RotatedToTokenId">The successor record when rotated.</param>
/// <param name="RevokedAt">The optional UTC revocation time.</param>
/// <param name="ReuseDetectedAt">The optional UTC reuse-detection time.</param>
public sealed record RefreshTokenRecord(
    int Version,
    Guid Id,
    Guid SessionId,
    Guid TokenFamilyId,
    string TokenHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    Guid? RotatedToTokenId,
    DateTimeOffset? RevokedAt,
    DateTimeOffset? ReuseDetectedAt)
{
    /// <inheritdoc />
    public override string ToString() => $"{nameof(RefreshTokenRecord)} {{ Id = {Id}, TokenHash = [REDACTED] }}";
}
