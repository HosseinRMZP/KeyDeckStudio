using KeyDeckStudio.Community.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Provider-neutral EF model for the disabled Community Identity persistence boundary.</summary>
public sealed class CommunityIdentityDbContext(
    DbContextOptions<CommunityIdentityDbContext> options) : DbContext(options)
{
    internal DbSet<UserAccountEntity> UserAccounts => Set<UserAccountEntity>();

    internal DbSet<ExternalIdentityEntity> ExternalIdentities => Set<ExternalIdentityEntity>();

    internal DbSet<UserSessionEntity> UserSessions => Set<UserSessionEntity>();

    internal DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();

    internal DbSet<AuthorizationCodeEntity> AuthorizationCodes => Set<AuthorizationCodeEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<UserAccountEntity>(entity =>
        {
            entity.ToTable("IdentityUserAccounts");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).ValueGeneratedNever();
            entity.Property(value => value.SchemaVersion).IsRequired();
            entity.Property(value => value.Status).IsRequired();
            entity.Property(value => value.SecurityVersion).IsRequired();
            entity.Property(value => value.Revision).IsRequired().IsConcurrencyToken();
            entity.HasIndex(value => value.Status);
        });

        modelBuilder.Entity<ExternalIdentityEntity>(entity =>
        {
            entity.ToTable("IdentityExternalIdentities");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).ValueGeneratedNever();
            entity.Property(value => value.SchemaVersion).IsRequired();
            entity.Property(value => value.Issuer).HasMaxLength(512).IsRequired();
            entity.Property(value => value.Subject).HasMaxLength(256).IsRequired();
            entity.Property(value => value.Revision).IsRequired().IsConcurrencyToken();
            entity.HasIndex(value => new { value.Issuer, value.Subject }).IsUnique();
            entity.HasIndex(value => value.UserAccountId);
            entity.HasOne<UserAccountEntity>()
                .WithMany()
                .HasForeignKey(value => value.UserAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserSessionEntity>(entity =>
        {
            entity.ToTable("IdentityUserSessions");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).ValueGeneratedNever();
            entity.Property(value => value.SchemaVersion).IsRequired();
            entity.Property(value => value.Revision).IsRequired().IsConcurrencyToken();
            entity.HasIndex(value => value.TokenFamilyId).IsUnique();
            entity.HasIndex(value => new { value.UserAccountId, value.CreatedAt });
            entity.HasOne<UserAccountEntity>()
                .WithMany()
                .HasForeignKey(value => value.UserAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RefreshTokenEntity>(entity =>
        {
            entity.ToTable("IdentityRefreshTokens");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).ValueGeneratedNever();
            entity.Property(value => value.SchemaVersion).IsRequired();
            entity.Property(value => value.TokenHash).HasMaxLength(512).IsRequired();
            entity.Property(value => value.Revision).IsRequired().IsConcurrencyToken();
            entity.HasIndex(value => value.TokenHash).IsUnique();
            entity.HasIndex(value => new { value.TokenFamilyId, value.CreatedAt });
            entity.HasIndex(value => value.SessionId);
            entity.HasOne<UserSessionEntity>()
                .WithMany()
                .HasForeignKey(value => value.SessionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<RefreshTokenEntity>()
                .WithMany()
                .HasForeignKey(value => value.RotatedToTokenId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuthorizationCodeEntity>(entity =>
        {
            entity.ToTable("IdentityAuthorizationCodes");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).ValueGeneratedNever();
            entity.Property(value => value.SchemaVersion).IsRequired();
            entity.Property(value => value.CodeHash).HasMaxLength(512).IsRequired();
            entity.Property(value => value.RedirectUri).HasMaxLength(2048).IsRequired();
            entity.Property(value => value.StateHash).HasMaxLength(512).IsRequired();
            entity.Property(value => value.NonceHash).HasMaxLength(512).IsRequired();
            entity.Property(value => value.PkceMethod).IsRequired();
            entity.Property(value => value.PkceChallenge).HasMaxLength(43).IsRequired();
            entity.Property(value => value.Revision).IsRequired().IsConcurrencyToken();
            entity.HasIndex(value => value.CodeHash).IsUnique();
            entity.HasIndex(value => value.ExpiresAt);
            entity.HasOne<UserAccountEntity>()
                .WithMany()
                .HasForeignKey(value => value.UserAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
