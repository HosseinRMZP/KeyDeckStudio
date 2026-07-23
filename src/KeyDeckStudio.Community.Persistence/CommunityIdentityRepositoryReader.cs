using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered bounded EF implementation of Identity repository reads.</summary>
public sealed class CommunityIdentityRepositoryReader(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory) :
    IIdentityRepositoryReader
{
    private const int MaximumSessionsPerAccount = 64;
    private const int MaximumTokenRecordsPerFamily = 64;

    /// <inheritdoc />
    public async ValueTask<UserAccount?> GetAccountAsync(
        Guid userAccountId,
        CancellationToken cancellationToken)
    {
        ValidateId(userAccountId, nameof(userAccountId));
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.UserAccounts
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == userAccountId, cancellationToken)
            .ConfigureAwait(false);
        return entity is null ? null : CommunityIdentityEntityMapper.ToAccount(entity);
    }

    /// <inheritdoc />
    public async ValueTask<AccountIdentityLink?> FindIdentityLinkAsync(
        ExternalIdentityKey identityKey,
        CancellationToken cancellationToken)
    {
        AccountSessionContractValidator.Validate(identityKey);
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var issuer = identityKey.Issuer.OriginalString;
        var subject = identityKey.Subject;
        var entity = await context.ExternalIdentities
            .AsNoTracking()
            .SingleOrDefaultAsync(
                value => value.Issuer == issuer && value.Subject == subject,
                cancellationToken)
            .ConfigureAwait(false);
        return entity is null ? null : CommunityIdentityEntityMapper.ToLink(entity);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<UserSession>> GetSessionsAsync(
        Guid userAccountId,
        CancellationToken cancellationToken)
    {
        ValidateId(userAccountId, nameof(userAccountId));
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entities = await context.UserSessions
            .AsNoTracking()
            .Where(value => value.UserAccountId == userAccountId)
            .Take(MaximumSessionsPerAccount + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        ThrowIfOverBound(entities.Length, MaximumSessionsPerAccount);
        return entities
            .Select(CommunityIdentityEntityMapper.ToSession)
            .OrderBy(value => value.CreatedAt)
            .ThenBy(value => value.Id)
            .ToArray();
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<RefreshTokenRecord>> GetTokenFamilyAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken)
    {
        ValidateId(tokenFamilyId, nameof(tokenFamilyId));
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entities = await context.RefreshTokens
            .AsNoTracking()
            .Where(value => value.TokenFamilyId == tokenFamilyId)
            .Take(MaximumTokenRecordsPerFamily + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        ThrowIfOverBound(entities.Length, MaximumTokenRecordsPerFamily);
        return entities
            .Select(CommunityIdentityEntityMapper.ToToken)
            .OrderBy(value => value.CreatedAt)
            .ThenBy(value => value.Id)
            .ToArray();
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ThrowIfOverBound(int count, int maximum)
    {
        if (count > maximum)
        {
            throw new InvalidOperationException("Persisted identity data exceeds its read bound.");
        }
    }
}
