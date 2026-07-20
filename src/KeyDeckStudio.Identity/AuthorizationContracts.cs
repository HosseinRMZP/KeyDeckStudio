namespace KeyDeckStudio.Identity;

/// <summary>Supported proof-key challenge methods for future desktop authorization.</summary>
public enum PkceChallengeMethod
{
    /// <summary>SHA-256 followed by unpadded Base64url encoding.</summary>
    S256 = 0,
}

/// <summary>Terminal result of an atomic authorization-code consume attempt.</summary>
public enum AuthorizationCodeConsumeStatus
{
    /// <summary>The code was consumed exactly once.</summary>
    Consumed = 0,
    /// <summary>No matching code hash exists.</summary>
    NotFound = 1,
    /// <summary>The code has expired.</summary>
    Expired = 2,
    /// <summary>The code was already consumed.</summary>
    AlreadyConsumed = 3,
    /// <summary>The redirect URI was not an exact match.</summary>
    RedirectMismatch = 4,
    /// <summary>The derived proof-key challenge did not match.</summary>
    PkceMismatch = 5,
}

/// <summary>Reasons a future refresh-token family may be revoked.</summary>
public enum TokenFamilyRevocationReason
{
    /// <summary>A previously used refresh token was presented again.</summary>
    ReuseDetected = 0,
    /// <summary>The owner requested logout from the current session.</summary>
    Logout = 1,
    /// <summary>The owner requested logout from every session.</summary>
    LogoutAll = 2,
    /// <summary>A security response invalidated the family.</summary>
    SecurityEvent = 3,
}

/// <summary>An S256 proof-key challenge; it never contains the verifier.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Method">The challenge method.</param>
/// <param name="Value">The unpadded Base64url challenge.</param>
public sealed record PkceChallenge(int Version, PkceChallengeMethod Method, string Value);

/// <summary>Server metadata for a short-lived, single-use authorization code.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="Id">The opaque record ID.</param>
/// <param name="UserAccountId">The authenticated account ID.</param>
/// <param name="CodeHash">A keyed hash of the authorization code.</param>
/// <param name="RedirectUri">The exact loopback redirect URI requested at authorization time.</param>
/// <param name="StateHash">A hash of the required client state value.</param>
/// <param name="NonceHash">A hash of the required OpenID nonce.</param>
/// <param name="PkceChallenge">The required S256 proof-key challenge.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="ExpiresAt">The UTC expiry, at most ten minutes after creation.</param>
/// <param name="ConsumedAt">The UTC consume time, or null before use.</param>
public sealed record AuthorizationCodeRecord(
    int Version,
    Guid Id,
    Guid UserAccountId,
    string CodeHash,
    Uri RedirectUri,
    string StateHash,
    string NonceHash,
    PkceChallenge PkceChallenge,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ConsumedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AuthorizationCodeRecord)} {{ Id = {Id}, CodeHash = [REDACTED], StateHash = [REDACTED], NonceHash = [REDACTED] }}";
}

/// <summary>A redemption request containing only pre-hashed or derived proof values.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="CodeHash">The keyed hash of the presented authorization code.</param>
/// <param name="RedirectUri">The redirect URI presented during redemption.</param>
/// <param name="DerivedPkceChallenge">The S256 challenge derived from the presented verifier.</param>
/// <param name="RedeemedAt">The UTC redemption time.</param>
public sealed record AuthorizationCodeRedemption(
    int Version,
    string CodeHash,
    Uri RedirectUri,
    string DerivedPkceChallenge,
    DateTimeOffset RedeemedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AuthorizationCodeRedemption)} {{ CodeHash = [REDACTED], DerivedPkceChallenge = [REDACTED] }}";
}

/// <summary>The outcome of an atomic authorization-code consume attempt.</summary>
/// <param name="Status">The terminal consume status.</param>
/// <param name="ConsumedRecord">The updated record only when consumption succeeds.</param>
public sealed record AuthorizationCodeConsumeResult(
    AuthorizationCodeConsumeStatus Status,
    AuthorizationCodeRecord? ConsumedRecord);

/// <summary>A request to atomically revoke a future refresh-token family.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="TokenFamilyId">The family to revoke.</param>
/// <param name="Reason">The revocation reason.</param>
/// <param name="OccurredAt">The UTC event time.</param>
public sealed record TokenFamilyRevocation(
    int Version,
    Guid TokenFamilyId,
    TokenFamilyRevocationReason Reason,
    DateTimeOffset OccurredAt);

/// <summary>The state updates required after detecting refresh-token reuse.</summary>
/// <param name="TokenRecord">The updated token record.</param>
/// <param name="FamilyRevocation">The required family-wide revocation.</param>
public sealed record RefreshTokenReuseResult(
    RefreshTokenRecord TokenRecord,
    TokenFamilyRevocation FamilyRevocation);

/// <summary>Requires a production store to consume authorization codes atomically.</summary>
public interface IAuthorizationCodeConsumer
{
    /// <summary>Attempts one atomic consume operation.</summary>
    /// <param name="request">Validated, pre-hashed redemption metadata.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The consume outcome.</returns>
    ValueTask<AuthorizationCodeConsumeResult> TryConsumeAsync(
        AuthorizationCodeRedemption request,
        CancellationToken cancellationToken);
}

/// <summary>Requires a production store to revoke a token family atomically.</summary>
public interface ITokenFamilyRevoker
{
    /// <summary>Revokes the specified family idempotently.</summary>
    /// <param name="request">The validated revocation request.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>A task that completes after the atomic state change.</returns>
    ValueTask RevokeAsync(TokenFamilyRevocation request, CancellationToken cancellationToken);
}
