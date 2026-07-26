using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>
/// Unregistered composition of the reviewed relational Identity workflow adapters.
/// </summary>
public sealed class CommunityIdentityWorkflowRepository :
    IIdentityWorkflowRepository
{
    private readonly CommunityIdentityRepositoryReader reader;
    private readonly CommunityIdentityCreateOrLinkRepository createOrLink;
    private readonly CommunityIdentityUnlinkRepository unlink;
    private readonly CommunityIdentityRefreshTokenRepository refreshTokens;
    private readonly CommunityIdentityLogoutRepository logout;
    private readonly CommunityIdentityLogoutAllRepository logoutAll;
    private readonly CommunityIdentityAuthorizationCodeRepository authorizationCodes;
    private readonly CommunityIdentityTokenFamilyRepository tokenFamilies;

    /// <summary>Composes reviewed adapters over one context factory without opening a connection.</summary>
    public CommunityIdentityWorkflowRepository(
        IDbContextFactory<CommunityIdentityDbContext> contextFactory)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);
        reader = new CommunityIdentityRepositoryReader(contextFactory);
        createOrLink = new CommunityIdentityCreateOrLinkRepository(contextFactory);
        unlink = new CommunityIdentityUnlinkRepository(contextFactory);
        refreshTokens = new CommunityIdentityRefreshTokenRepository(contextFactory);
        logout = new CommunityIdentityLogoutRepository(contextFactory);
        logoutAll = new CommunityIdentityLogoutAllRepository(contextFactory);
        authorizationCodes = new CommunityIdentityAuthorizationCodeRepository(contextFactory);
        tokenFamilies = new CommunityIdentityTokenFamilyRepository(contextFactory);
    }

    /// <inheritdoc />
    public ValueTask<UserAccount?> GetAccountAsync(
        Guid userAccountId,
        CancellationToken cancellationToken) =>
        reader.GetAccountAsync(userAccountId, cancellationToken);

    /// <inheritdoc />
    public ValueTask<AccountIdentityLink?> FindIdentityLinkAsync(
        ExternalIdentityKey identityKey,
        CancellationToken cancellationToken) =>
        reader.FindIdentityLinkAsync(identityKey, cancellationToken);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<UserSession>> GetSessionsAsync(
        Guid userAccountId,
        CancellationToken cancellationToken) =>
        reader.GetSessionsAsync(userAccountId, cancellationToken);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<RefreshTokenRecord>> GetTokenFamilyAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken) =>
        reader.GetTokenFamilyAsync(tokenFamilyId, cancellationToken);

    /// <inheritdoc />
    public ValueTask<CreateOrLinkIdentityResult> CreateOrLinkAsync(
        CreateOrLinkIdentityCommand command,
        CancellationToken cancellationToken) =>
        createOrLink.CreateOrLinkAsync(command, cancellationToken);

    /// <inheritdoc />
    public ValueTask<AccountUnlinkDecision> UnlinkAsync(
        AccountUnlinkRequest request,
        CancellationToken cancellationToken) =>
        unlink.UnlinkAsync(request, cancellationToken);

    /// <inheritdoc />
    public ValueTask<RefreshTokenRotationResult?> RotateRefreshTokenAsync(
        RotateRefreshTokenCommand command,
        CancellationToken cancellationToken) =>
        refreshTokens.RotateAsync(command, cancellationToken);

    /// <inheritdoc />
    public ValueTask<SessionLogoutResult?> LogoutAsync(
        LogoutSessionCommand command,
        CancellationToken cancellationToken) =>
        logout.LogoutAsync(command, cancellationToken);

    /// <inheritdoc />
    public ValueTask<LogoutAllResult?> LogoutAllAsync(
        LogoutAllSessionsCommand command,
        CancellationToken cancellationToken) =>
        logoutAll.LogoutAllAsync(command, cancellationToken);

    /// <inheritdoc />
    public ValueTask<AuthorizationCodeConsumeResult> TryConsumeAsync(
        AuthorizationCodeRedemption request,
        CancellationToken cancellationToken) =>
        authorizationCodes.TryConsumeAsync(request, cancellationToken);

    /// <inheritdoc />
    public ValueTask RevokeAsync(
        TokenFamilyRevocation request,
        CancellationToken cancellationToken) =>
        tokenFamilies.RevokeAsync(request, cancellationToken);
}
