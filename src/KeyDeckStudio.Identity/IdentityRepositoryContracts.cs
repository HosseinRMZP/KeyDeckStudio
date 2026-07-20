namespace KeyDeckStudio.Identity;

/// <summary>An atomic request to create an account or link an identity to an existing account.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="ProposedAccount">The account to create when it does not exist.</param>
/// <param name="ProposedLink">The exact issuer/subject link to create.</param>
/// <param name="LinkRequest">The recent-authenticated link request.</param>
public sealed record CreateOrLinkIdentityCommand(
    int Version,
    UserAccount ProposedAccount,
    AccountIdentityLink ProposedLink,
    AccountLinkRequest LinkRequest);

/// <summary>The result of an atomic create-or-link operation.</summary>
/// <param name="Decision">The account-linking decision.</param>
/// <param name="AccountCreated">Whether this operation created the account.</param>
/// <param name="Account">The resulting account when successful or already linked.</param>
/// <param name="Link">The resulting link when successful or already linked.</param>
public sealed record CreateOrLinkIdentityResult(
    AccountLinkDecision Decision,
    bool AccountCreated,
    UserAccount? Account,
    AccountIdentityLink? Link);

/// <summary>An atomic refresh-token rotation request containing no plaintext token.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="CurrentTokenId">The stored current-token record ID.</param>
/// <param name="Successor">The pre-hashed successor record.</param>
/// <param name="RotatedAt">The UTC rotation time.</param>
public sealed record RotateRefreshTokenCommand(
    int Version,
    Guid CurrentTokenId,
    RefreshTokenRecord Successor,
    DateTimeOffset RotatedAt);

/// <summary>An atomic single-session logout request.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="SessionId">The session to revoke.</param>
/// <param name="LoggedOutAt">The UTC logout time.</param>
public sealed record LogoutSessionCommand(int Version, Guid SessionId, DateTimeOffset LoggedOutAt);

/// <summary>An atomic account-wide logout request.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="UserAccountId">The account whose sessions must be revoked.</param>
/// <param name="LoggedOutAt">The UTC logout time.</param>
public sealed record LogoutAllSessionsCommand(int Version, Guid UserAccountId, DateTimeOffset LoggedOutAt);

/// <summary>Read-only bounded identity repository queries.</summary>
public interface IIdentityRepositoryReader
{
    /// <summary>Gets an account by opaque ID.</summary>
    /// <param name="userAccountId">The account ID.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The account, or null.</returns>
    ValueTask<UserAccount?> GetAccountAsync(Guid userAccountId, CancellationToken cancellationToken);

    /// <summary>Finds the unique link for an exact issuer/subject pair.</summary>
    /// <param name="identityKey">The exact identity key.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The link, or null.</returns>
    ValueTask<AccountIdentityLink?> FindIdentityLinkAsync(
        ExternalIdentityKey identityKey,
        CancellationToken cancellationToken);

    /// <summary>Gets a bounded account-session snapshot.</summary>
    /// <param name="userAccountId">The account ID.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>At most the supported session limit.</returns>
    ValueTask<IReadOnlyList<UserSession>> GetSessionsAsync(
        Guid userAccountId,
        CancellationToken cancellationToken);

    /// <summary>Gets a bounded token-family snapshot.</summary>
    /// <param name="tokenFamilyId">The family ID.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>At most the supported token-record limit.</returns>
    ValueTask<IReadOnlyList<RefreshTokenRecord>> GetTokenFamilyAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken);
}

/// <summary>
/// Atomic use-case boundary for future Identity persistence. Implementations must commit all
/// state changes or none and must enforce issuer/subject and token-record uniqueness.
/// </summary>
public interface IIdentityWorkflowRepository :
    IIdentityRepositoryReader,
    IAuthorizationCodeConsumer,
    ITokenFamilyRevoker
{
    /// <summary>Creates an account or links an identity atomically.</summary>
    /// <param name="command">The validated command.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The deterministic outcome.</returns>
    ValueTask<CreateOrLinkIdentityResult> CreateOrLinkAsync(
        CreateOrLinkIdentityCommand command,
        CancellationToken cancellationToken);

    /// <summary>Unlinks an identity atomically while preserving a usable sign-in method.</summary>
    /// <param name="request">The validated unlink request.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The deterministic decision.</returns>
    ValueTask<AccountUnlinkDecision> UnlinkAsync(
        AccountUnlinkRequest request,
        CancellationToken cancellationToken);

    /// <summary>Rotates a pre-hashed refresh-token record atomically.</summary>
    /// <param name="command">The validated rotation command.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The transition result, or null when the current record does not exist.</returns>
    ValueTask<RefreshTokenRotationResult?> RotateRefreshTokenAsync(
        RotateRefreshTokenCommand command,
        CancellationToken cancellationToken);

    /// <summary>Revokes one session and its family atomically.</summary>
    /// <param name="command">The validated logout request.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The result, or null when the session does not exist.</returns>
    ValueTask<SessionLogoutResult?> LogoutAsync(
        LogoutSessionCommand command,
        CancellationToken cancellationToken);

    /// <summary>Revokes every account session and family atomically.</summary>
    /// <param name="command">The validated logout-all request.</param>
    /// <param name="cancellationToken">Cancellation for the bounded operation.</param>
    /// <returns>The result, or null when the account does not exist.</returns>
    ValueTask<LogoutAllResult?> LogoutAllAsync(
        LogoutAllSessionsCommand command,
        CancellationToken cancellationToken);
}
