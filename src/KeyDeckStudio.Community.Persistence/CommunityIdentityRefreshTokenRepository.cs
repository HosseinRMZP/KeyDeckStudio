using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered transactional persistence adapter for refresh-token rotation.</summary>
public sealed class CommunityIdentityRefreshTokenRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory)
{
    /// <summary>Rotates one stored hashed token into one pre-hashed successor.</summary>
    public async ValueTask<RefreshTokenRotationResult?> RotateAsync(
        RotateRefreshTokenCommand command,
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

        var currentEntity = await context.RefreshTokens
            .SingleOrDefaultAsync(
                value => value.Id == command.CurrentTokenId,
                cancellationToken)
            .ConfigureAwait(false);
        if (currentEntity is null)
        {
            return null;
        }

        var current = CommunityIdentityEntityMapper.ToToken(currentEntity);
        var result = SessionLifecycleTransitions.RotateRefreshToken(
            current,
            command.Successor,
            command.RotatedAt);
        if (result.Status != RefreshTokenRotationStatus.Rotated)
        {
            return result;
        }

        if (await context.RefreshTokens.AnyAsync(
                value =>
                    value.Id == command.Successor.Id ||
                    value.TokenHash == command.Successor.TokenHash,
                cancellationToken)
            .ConfigureAwait(false))
        {
            throw new InvalidOperationException("The successor token record is not unique.");
        }

        if (currentEntity.Revision == long.MaxValue)
        {
            throw new InvalidOperationException("The token revision cannot be incremented safely.");
        }

        currentEntity.RotatedToTokenId = command.Successor.Id;
        currentEntity.Revision++;
        context.RefreshTokens.Add(CommunityIdentityEntityMapper.ToEntity(command.Successor));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }
}
