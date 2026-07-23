namespace KeyDeckStudio.Community.Persistence.Entities;

internal sealed class UserAccountEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public int Status { get; set; }

    public long SecurityVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public long Revision { get; set; }
}

internal sealed class ExternalIdentityEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public Guid UserAccountId { get; set; }

    public string Issuer { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public long Revision { get; set; }
}

internal sealed class UserSessionEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public Guid UserAccountId { get; set; }

    public Guid TokenFamilyId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public long Revision { get; set; }
}

internal sealed class RefreshTokenEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public Guid SessionId { get; set; }

    public Guid TokenFamilyId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public Guid? RotatedToTokenId { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset? ReuseDetectedAt { get; set; }

    public long Revision { get; set; }
}

internal sealed class AuthorizationCodeEntity
{
    public Guid Id { get; set; }

    public int SchemaVersion { get; set; }

    public Guid UserAccountId { get; set; }

    public string CodeHash { get; set; } = string.Empty;

    public string RedirectUri { get; set; } = string.Empty;

    public string StateHash { get; set; } = string.Empty;

    public string NonceHash { get; set; } = string.Empty;

    public int PkceMethod { get; set; }

    public string PkceChallenge { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public long Revision { get; set; }
}
