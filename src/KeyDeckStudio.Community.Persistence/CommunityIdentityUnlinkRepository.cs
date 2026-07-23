using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered transactional persistence adapter for Identity unlink.</summary>
public sealed class CommunityIdentityUnlinkRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory)
{
    private const int MaximumIdentityLinksPerAccount = 16;

    /// <summary>Unlinks one owned identity while preserving a usable sign-in method.</summary>
    public async ValueTask<AccountUnlinkDecision> UnlinkAsync(
        AccountUnlinkRequest request,
        CancellationToken cancellationToken)
    {
        AccountSessionContractValidator.Validate(request);
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);

        var accountEntity = await context.UserAccounts
            .SingleOrDefaultAsync(
                value => value.Id == request.UserAccountId,
                cancellationToken)
            .ConfigureAwait(false);
        if (accountEntity is null)
        {
            return AccountUnlinkDecision.AccountUnavailable;
        }

        var linkEntities = await context.ExternalIdentities
            .Where(value => value.UserAccountId == request.UserAccountId)
            .Take(MaximumIdentityLinksPerAccount + 1)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (linkEntities.Length > MaximumIdentityLinksPerAccount)
        {
            throw new InvalidOperationException("Persisted identity data exceeds its unlink bound.");
        }

        var account = CommunityIdentityEntityMapper.ToAccount(accountEntity);
        var links = linkEntities
            .Select(CommunityIdentityEntityMapper.ToLink)
            .ToArray();
        var decision = AccountLinkingPolicies.EvaluateUnlink(account, request, links);
        if (decision != AccountUnlinkDecision.Allowed)
        {
            return decision;
        }

        var entity = linkEntities.Single(value => value.Id == request.IdentityLinkId);
        context.ExternalIdentities.Remove(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return AccountUnlinkDecision.Allowed;
    }
}
