using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>
/// Unregistered transactional persistence adapter for the create-or-link Identity workflow.
/// </summary>
/// <remarks>
/// This deliberately narrow adapter does not implement the complete
/// <see cref="IIdentityWorkflowRepository"/> contract and is not runtime-ready.
/// </remarks>
public sealed class CommunityIdentityCreateOrLinkRepository(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory)
{
    private const int MaximumIdentityLinksPerAccount = 16;

    /// <summary>Creates an account and exact verified identity link atomically.</summary>
    public async ValueTask<CreateOrLinkIdentityResult> CreateOrLinkAsync(
        CreateOrLinkIdentityCommand command,
        CancellationToken cancellationToken)
    {
        IdentityRepositoryContractValidator.Validate(command);
        cancellationToken.ThrowIfCancellationRequested();

        return await CommunityPostgreSqlSerializableRetryExecutor.ExecuteAsync(
            token => CreateOrLinkOnceAsync(command, token),
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<CreateOrLinkIdentityResult> CreateOrLinkOnceAsync(
        CreateOrLinkIdentityCommand command,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);

        var accountEntity = await context.UserAccounts
            .SingleOrDefaultAsync(
                value => value.Id == command.ProposedAccount.Id,
                cancellationToken)
            .ConfigureAwait(false);
        var issuer = command.LinkRequest.IdentityKey.Issuer.OriginalString;
        var subject = command.LinkRequest.IdentityKey.Subject;
        var linkEntity = await context.ExternalIdentities
            .SingleOrDefaultAsync(
                value => value.Issuer == issuer && value.Subject == subject,
                cancellationToken)
            .ConfigureAwait(false);

        var account = accountEntity is null
            ? command.ProposedAccount
            : CommunityIdentityEntityMapper.ToAccount(accountEntity);
        var existingLink = linkEntity is null
            ? null
            : CommunityIdentityEntityMapper.ToLink(linkEntity);
        var decision = AccountLinkingPolicies.EvaluateLink(
            account,
            command.LinkRequest,
            existingLink);
        if (decision != AccountLinkDecision.Allowed)
        {
            return new CreateOrLinkIdentityResult(
                decision,
                false,
                decision == AccountLinkDecision.AlreadyLinked ? account : null,
                decision == AccountLinkDecision.AlreadyLinked ? existingLink : null);
        }

        var linkCount = await context.ExternalIdentities
            .CountAsync(
                value => value.UserAccountId == account.Id,
                cancellationToken)
            .ConfigureAwait(false);
        if (linkCount >= MaximumIdentityLinksPerAccount)
        {
            throw new InvalidOperationException("The bounded identity-link limit has been reached.");
        }

        if (await context.ExternalIdentities
            .AnyAsync(value => value.Id == command.ProposedLink.Id, cancellationToken)
            .ConfigureAwait(false))
        {
            throw new InvalidOperationException("The identity-link ID is not unique.");
        }

        var accountCreated = accountEntity is null;
        if (accountCreated)
        {
            context.UserAccounts.Add(CommunityIdentityEntityMapper.ToEntity(command.ProposedAccount));
        }

        context.ExternalIdentities.Add(CommunityIdentityEntityMapper.ToEntity(command.ProposedLink));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new CreateOrLinkIdentityResult(
            AccountLinkDecision.Allowed,
            accountCreated,
            account,
            command.ProposedLink);
    }

}
