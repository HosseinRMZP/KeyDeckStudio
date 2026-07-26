using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered transactional refresh-token family revoker.</summary>
public sealed class CommunityIdentityTokenFamilyRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory) :
    ITokenFamilyRevoker
{
    private const int MaximumSessionsPerAccount = 64;
    private const int MaximumTokenRecordsPerFamily = 128;

    /// <inheritdoc />
    public async ValueTask RevokeAsync(
        TokenFamilyRevocation request,
        CancellationToken cancellationToken)
    {
        AuthorizationContractValidator.Validate(request);
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);

        var sessionEntities = await context.UserSessions
            .Where(value => value.TokenFamilyId == request.TokenFamilyId)
            .Take(MaximumSessionsPerAccount + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        var tokenEntities = await context.RefreshTokens
            .Where(value => value.TokenFamilyId == request.TokenFamilyId)
            .Take(MaximumTokenRecordsPerFamily + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (sessionEntities.Length > MaximumSessionsPerAccount ||
            tokenEntities.Length > MaximumTokenRecordsPerFamily)
        {
            throw new InvalidOperationException("Persisted token-family data exceeds its revocation bound.");
        }

        var result = SessionLifecycleTransitions.RevokeFamily(
            sessionEntities.Select(CommunityIdentityEntityMapper.ToSession).ToArray(),
            tokenEntities.Select(CommunityIdentityEntityMapper.ToToken).ToArray(),
            request);
        var sessionsById = result.Sessions.ToDictionary(value => value.Id);
        var tokensById = result.Tokens.ToDictionary(value => value.Id);
        var changed = false;

        foreach (var entity in sessionEntities)
        {
            var updated = sessionsById[entity.Id];
            if (entity.RevokedAt == updated.RevokedAt)
            {
                continue;
            }

            IncrementRevision(entity.Revision, "session");
            entity.RevokedAt = updated.RevokedAt;
            entity.Revision++;
            changed = true;
        }

        foreach (var entity in tokenEntities)
        {
            var updated = tokensById[entity.Id];
            if (entity.RevokedAt == updated.RevokedAt)
            {
                continue;
            }

            IncrementRevision(entity.Revision, "token");
            entity.RevokedAt = updated.RevokedAt;
            entity.Revision++;
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void IncrementRevision(long revision, string recordType)
    {
        if (revision == long.MaxValue)
        {
            throw new InvalidOperationException(
                $"The {recordType} revision cannot be incremented safely.");
        }
    }
}
