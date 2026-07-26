using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered transactional single-session logout adapter.</summary>
public sealed class CommunityIdentityLogoutRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory)
{
    private const int MaximumTokenRecordsPerFamily = 128;

    /// <summary>Revokes one session and its complete hashed token family atomically.</summary>
    public async ValueTask<SessionLogoutResult?> LogoutAsync(
        LogoutSessionCommand command,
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
        var sessionEntity = await context.UserSessions
            .SingleOrDefaultAsync(
                value => value.Id == command.SessionId,
                cancellationToken)
            .ConfigureAwait(false);
        if (sessionEntity is null)
        {
            return null;
        }

        var session = CommunityIdentityEntityMapper.ToSession(sessionEntity);
        var logout = SessionLifecycleTransitions.Logout(session, command.LoggedOutAt);
        var tokenEntities = await context.RefreshTokens
            .Where(value => value.TokenFamilyId == session.TokenFamilyId)
            .Take(MaximumTokenRecordsPerFamily + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (tokenEntities.Length > MaximumTokenRecordsPerFamily)
        {
            throw new InvalidOperationException("Persisted token-family data exceeds its logout bound.");
        }

        var revoked = SessionLifecycleTransitions.RevokeFamily(
            [session],
            tokenEntities.Select(CommunityIdentityEntityMapper.ToToken).ToArray(),
            logout.FamilyRevocation);
        var changed = false;
        var updatedSession = revoked.Sessions.Single();
        if (sessionEntity.RevokedAt != updatedSession.RevokedAt)
        {
            EnsureRevisionCanIncrement(sessionEntity.Revision, "session");
            sessionEntity.RevokedAt = updatedSession.RevokedAt;
            sessionEntity.Revision++;
            changed = true;
        }

        var tokensById = revoked.Tokens.ToDictionary(value => value.Id);
        foreach (var entity in tokenEntities)
        {
            var updated = tokensById[entity.Id];
            if (entity.RevokedAt == updated.RevokedAt)
            {
                continue;
            }

            EnsureRevisionCanIncrement(entity.Revision, "token");
            entity.RevokedAt = updated.RevokedAt;
            entity.Revision++;
            changed = true;
        }

        if (changed)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        return logout;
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
