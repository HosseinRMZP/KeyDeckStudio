namespace KeyDeckStudio.Identity;

/// <summary>Deterministic outcomes for linking an external identity.</summary>
public enum AccountLinkDecision
{
    /// <summary>The requested link may be created atomically.</summary>
    Allowed = 0,
    /// <summary>The operation requires newer authentication.</summary>
    RecentAuthenticationRequired = 1,
    /// <summary>The exact issuer and subject are already linked to this account.</summary>
    AlreadyLinked = 2,
    /// <summary>The exact issuer and subject belong to another account.</summary>
    LinkedToDifferentAccount = 3,
    /// <summary>The account cannot currently be modified.</summary>
    AccountUnavailable = 4,
}

/// <summary>Deterministic outcomes for unlinking an external identity.</summary>
public enum AccountUnlinkDecision
{
    /// <summary>The identity may be unlinked atomically.</summary>
    Allowed = 0,
    /// <summary>The operation requires newer authentication.</summary>
    RecentAuthenticationRequired = 1,
    /// <summary>The identity is not linked to the requesting account.</summary>
    IdentityNotOwned = 2,
    /// <summary>Removing the identity would leave the account without a usable sign-in method.</summary>
    WouldRemoveFinalIdentity = 3,
    /// <summary>The account cannot currently be modified.</summary>
    AccountUnavailable = 4,
}

/// <summary>Outcomes for a pure refresh-token rotation attempt.</summary>
public enum RefreshTokenRotationStatus
{
    /// <summary>The current record now points to the successor.</summary>
    Rotated = 0,
    /// <summary>The current record already has a successor.</summary>
    AlreadyRotated = 1,
    /// <summary>The current record is revoked or marked for reuse.</summary>
    Revoked = 2,
    /// <summary>The current record is expired.</summary>
    Expired = 3,
    /// <summary>The successor does not belong to the same session and family.</summary>
    FamilyMismatch = 4,
    /// <summary>The successor is not a fresh record created for this rotation.</summary>
    InvalidSuccessor = 5,
}

/// <summary>An external identity key based only on verified issuer and subject claims.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Issuer">The absolute HTTPS identity-provider issuer.</param>
/// <param name="Subject">The provider's stable subject claim.</param>
public sealed record ExternalIdentityKey(int Version, Uri Issuer, string Subject);

/// <summary>A durable association between an account and a verified external identity key.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Id">The opaque link ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="IdentityKey">The verified issuer and subject.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
public sealed record AccountIdentityLink(
    int Version,
    Guid Id,
    Guid UserAccountId,
    ExternalIdentityKey IdentityKey,
    DateTimeOffset CreatedAt);

/// <summary>A request to link an already verified external identity.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="UserAccountId">The requesting account ID.</param>
/// <param name="IdentityKey">The verified issuer and subject.</param>
/// <param name="AuthenticatedAt">The UTC time of recent account authentication.</param>
/// <param name="RequestedAt">The UTC operation time.</param>
public sealed record AccountLinkRequest(
    int Version,
    Guid UserAccountId,
    ExternalIdentityKey IdentityKey,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset RequestedAt);

/// <summary>A request to remove an external identity link.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="UserAccountId">The requesting account ID.</param>
/// <param name="IdentityLinkId">The link to remove.</param>
/// <param name="AuthenticatedAt">The UTC time of recent account authentication.</param>
/// <param name="RequestedAt">The UTC operation time.</param>
public sealed record AccountUnlinkRequest(
    int Version,
    Guid UserAccountId,
    Guid IdentityLinkId,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset RequestedAt);

/// <summary>Versioned security state invalidated by logout-all.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="SecurityVersion">A monotonic session-invalidation version.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record AccountSecurityState(
    int Version,
    Guid UserAccountId,
    long SecurityVersion,
    DateTimeOffset UpdatedAt);

/// <summary>The result of logging out one session.</summary>
/// <param name="Session">The revoked session.</param>
/// <param name="FamilyRevocation">The required family revocation.</param>
public sealed record SessionLogoutResult(
    UserSession Session,
    TokenFamilyRevocation FamilyRevocation);

/// <summary>The bounded state changes required by logout-all.</summary>
/// <param name="SecurityState">The incremented account security state.</param>
/// <param name="Sessions">The account sessions after revocation.</param>
/// <param name="FamilyRevocations">One idempotent request per token family.</param>
public sealed record LogoutAllResult(
    AccountSecurityState SecurityState,
    IReadOnlyList<UserSession> Sessions,
    IReadOnlyList<TokenFamilyRevocation> FamilyRevocations);

/// <summary>The result of a pure refresh-token rotation.</summary>
/// <param name="Status">The rotation status.</param>
/// <param name="CurrentToken">The current record, updated only on success.</param>
/// <param name="SuccessorToken">The accepted successor only on success.</param>
public sealed record RefreshTokenRotationResult(
    RefreshTokenRotationStatus Status,
    RefreshTokenRecord CurrentToken,
    RefreshTokenRecord? SuccessorToken);

/// <summary>The result of applying a family-wide revocation.</summary>
/// <param name="Sessions">Updated sessions.</param>
/// <param name="Tokens">Updated refresh-token records.</param>
public sealed record TokenFamilyRevocationResult(
    IReadOnlyList<UserSession> Sessions,
    IReadOnlyList<RefreshTokenRecord> Tokens);
