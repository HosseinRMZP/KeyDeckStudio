using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered transactional account-wide logout adapter.</summary>
public sealed class CommunityIdentityLogoutAllRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory)
{
    private const int MaximumSessionsPerAccount = 64;
    private const int MaximumTokenRecordsPerFamily = 128;
    private const int MaximumTokenRecordsPerAccount =
        MaximumSessionsPerAccount * MaximumTokenRecordsPerFamily;

    /// <summary>Increments security state and revokes every bounded session family atomically.</summary>
    public async ValueTask<LogoutAllResult?> LogoutAllAsync(
        LogoutAllSessionsCommand command,
        CancellationToken cancellationToken)
    {
        IdentityRepositoryContractValidator.Validate(command);
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);
        var accountEntity = await context.UserAccounts
            .SingleOrDefaultAsync(
                value => value.Id == command.UserAccountId,
                cancellationToken)
            .ConfigureAwait(false);
        if (accountEntity is null)
        {
            return null;
        }

        var sessionEntities = await context.UserSessions
            .Where(value => value.UserAccountId == command.UserAccountId)
            .Take(MaximumSessionsPerAccount + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (sessionEntities.Length > MaximumSessionsPerAccount)
        {
            throw new InvalidOperationException("Persisted session data exceeds its logout-all bound.");
        }

        var account = CommunityIdentityEntityMapper.ToAccount(accountEntity);
        var securityState = new AccountSecurityState(
            account.Version,
            account.Id,
            accountEntity.SecurityVersion,
            accountEntity.UpdatedAt);
        AccountSessionContractValidator.Validate(securityState);
        var sessions = sessionEntities
            .Select(CommunityIdentityEntityMapper.ToSession)
            .ToArray();
        var result = SessionLifecycleTransitions.LogoutAll(
            account,
            securityState,
            sessions,
            command.LoggedOutAt);

        var familyIds = sessions
            .Select(value => value.TokenFamilyId)
            .Distinct()
            .ToArray();
        var tokenEntities = familyIds.Length == 0
            ? []
            : await context.RefreshTokens
                .Where(value => familyIds.Contains(value.TokenFamilyId))
                .Take(MaximumTokenRecordsPerAccount + 1)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);
        if (tokenEntities.Length > MaximumTokenRecordsPerAccount ||
            tokenEntities
                .GroupBy(value => value.TokenFamilyId)
                .Any(group => group.Count() > MaximumTokenRecordsPerFamily))
        {
            throw new InvalidOperationException("Persisted token data exceeds its logout-all bound.");
        }

        EnsureRevisionCanIncrement(accountEntity.Revision, "account");
        accountEntity.SecurityVersion = result.SecurityState.SecurityVersion;
        accountEntity.UpdatedAt = result.SecurityState.UpdatedAt;
        accountEntity.Revision++;

        var sessionsById = result.Sessions.ToDictionary(value => value.Id);
        foreach (var entity in sessionEntities)
        {
            var updated = sessionsById[entity.Id];
            if (entity.RevokedAt == updated.RevokedAt)
            {
                continue;
            }

            EnsureRevisionCanIncrement(entity.Revision, "session");
            entity.RevokedAt = updated.RevokedAt;
            entity.Revision++;
        }

        foreach (var revocation in result.FamilyRevocations)
        {
            var familyEntities = tokenEntities
                .Where(value => value.TokenFamilyId == revocation.TokenFamilyId)
                .ToArray();
            var revoked = SessionLifecycleTransitions.RevokeFamily(
                [],
                familyEntities.Select(CommunityIdentityEntityMapper.ToToken).ToArray(),
                revocation);
            var tokensById = revoked.Tokens.ToDictionary(value => value.Id);
            foreach (var entity in familyEntities)
            {
                var updated = tokensById[entity.Id];
                if (entity.RevokedAt == updated.RevokedAt)
                {
                    continue;
                }

                EnsureRevisionCanIncrement(entity.Revision, "token");
                entity.RevokedAt = updated.RevokedAt;
                entity.Revision++;
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    private static void EnsureRevisionCanIncrement(long revision, string recordType)
    {
        if (revision == long.MaxValue)
        {
            throw new InvalidOperationException(
                $"The {recordType} revision cannot be incremented safely.");
        }
    }
}
