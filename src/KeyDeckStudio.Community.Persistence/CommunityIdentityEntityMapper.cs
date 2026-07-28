using KeyDeckStudio.Community.Persistence.Entities;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Persistence;

internal static class CommunityIdentityEntityMapper
{
    public static UserAccount ToAccount(UserAccountEntity value)
    {
        var result = new UserAccount(
            value.SchemaVersion,
            value.Id,
            (UserAccountStatus)value.Status,
            value.CreatedAt,
            value.UpdatedAt);
        IdentityContractValidator.Validate(result);
        return result;
    }

    public static AccountIdentityLink ToLink(ExternalIdentityEntity value)
    {
        if (!Uri.TryCreate(value.Issuer, UriKind.Absolute, out var issuer))
        {
            throw InvalidPersistedData();
        }

        var result = new AccountIdentityLink(
            value.SchemaVersion,
            value.Id,
            value.UserAccountId,
            new ExternalIdentityKey(value.SchemaVersion, issuer, value.Subject),
            value.CreatedAt);
        AccountSessionContractValidator.Validate(result);
        return result;
    }

    public static AccountSecurityState ToSecurityState(UserAccountEntity value)
    {
        var result = new AccountSecurityState(
            value.SchemaVersion,
            value.Id,
            value.SecurityVersion,
            value.UpdatedAt);
        AccountSessionContractValidator.Validate(result);
        return result;
    }

    public static UserSession ToSession(UserSessionEntity value)
    {
        var result = new UserSession(
            value.SchemaVersion,
            value.Id,
            value.UserAccountId,
            value.TokenFamilyId,
            value.CreatedAt,
            value.ExpiresAt,
            value.RevokedAt);
        IdentityContractValidator.Validate(result);
        return result;
    }

    public static RefreshTokenRecord ToToken(RefreshTokenEntity value)
    {
        var result = new RefreshTokenRecord(
            value.SchemaVersion,
            value.Id,
            value.SessionId,
            value.TokenFamilyId,
            value.TokenHash,
            value.CreatedAt,
            value.ExpiresAt,
            value.RotatedToTokenId,
            value.RevokedAt,
            value.ReuseDetectedAt);
        IdentityContractValidator.Validate(result);
        return result;
    }

    public static AuthorizationCodeRecord ToAuthorizationCode(AuthorizationCodeEntity value)
    {
        if (!Uri.TryCreate(value.RedirectUri, UriKind.Absolute, out var redirectUri))
        {
            throw InvalidPersistedData();
        }

        var result = new AuthorizationCodeRecord(
            value.SchemaVersion,
            value.Id,
            value.UserAccountId,
            value.CodeHash,
            redirectUri,
            value.StateHash,
            value.NonceHash,
            new PkceChallenge(
                value.SchemaVersion,
                (PkceChallengeMethod)value.PkceMethod,
                value.PkceChallenge),
            value.CreatedAt,
            value.ExpiresAt,
            value.ConsumedAt);
        AuthorizationContractValidator.Validate(result);
        return result;
    }

    public static UserAccountEntity ToEntity(UserAccount value) =>
        new()
        {
            Id = value.Id,
            SchemaVersion = value.Version,
            Status = (int)value.Status,
            SecurityVersion = 0,
            CreatedAt = value.CreatedAt,
            UpdatedAt = value.UpdatedAt,
            Revision = 0,
        };

    public static ExternalIdentityEntity ToEntity(AccountIdentityLink value) =>
        new()
        {
            Id = value.Id,
            SchemaVersion = value.Version,
            UserAccountId = value.UserAccountId,
            Issuer = value.IdentityKey.Issuer.OriginalString,
            Subject = value.IdentityKey.Subject,
            CreatedAt = value.CreatedAt,
            Revision = 0,
        };

    public static UserSessionEntity ToEntity(UserSession value) =>
        new()
        {
            Id = value.Id,
            SchemaVersion = value.Version,
            UserAccountId = value.UserAccountId,
            TokenFamilyId = value.TokenFamilyId,
            CreatedAt = value.CreatedAt,
            ExpiresAt = value.ExpiresAt,
            RevokedAt = value.RevokedAt,
            Revision = 0,
        };

    public static RefreshTokenEntity ToEntity(RefreshTokenRecord value) =>
        new()
        {
            Id = value.Id,
            SchemaVersion = value.Version,
            SessionId = value.SessionId,
            TokenFamilyId = value.TokenFamilyId,
            TokenHash = value.TokenHash,
            CreatedAt = value.CreatedAt,
            ExpiresAt = value.ExpiresAt,
            RotatedToTokenId = value.RotatedToTokenId,
            RevokedAt = value.RevokedAt,
            ReuseDetectedAt = value.ReuseDetectedAt,
            Revision = 0,
        };

    private static InvalidOperationException InvalidPersistedData() =>
        new("Persisted identity data is invalid.");
}
