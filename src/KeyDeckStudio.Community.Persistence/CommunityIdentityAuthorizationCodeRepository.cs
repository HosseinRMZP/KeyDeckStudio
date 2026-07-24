using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered transactional authorization-code consumer.</summary>
public sealed class CommunityIdentityAuthorizationCodeRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory) :
    IAuthorizationCodeConsumer
{
    /// <inheritdoc />
    public async ValueTask<AuthorizationCodeConsumeResult> TryConsumeAsync(
        AuthorizationCodeRedemption request,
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
        var entity = await context.AuthorizationCodes
            .SingleOrDefaultAsync(
                value => value.CodeHash == request.CodeHash,
                cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return new AuthorizationCodeConsumeResult(
                AuthorizationCodeConsumeStatus.NotFound,
                null);
        }

        var result = AuthorizationStateTransitions.TryConsume(
            CommunityIdentityEntityMapper.ToAuthorizationCode(entity),
            request);
        if (result.Status != AuthorizationCodeConsumeStatus.Consumed)
        {
            return result;
        }

        if (entity.Revision == long.MaxValue)
        {
            throw new InvalidOperationException("The authorization-code revision cannot be incremented safely.");
        }

        entity.ConsumedAt = request.RedeemedAt;
        entity.Revision++;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }
}
