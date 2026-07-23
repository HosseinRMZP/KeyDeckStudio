using System.Data;
using KeyDeckStudio.Community.Persistence.Entities;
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
            : ToAccount(accountEntity);
        var existingLink = linkEntity is null
            ? null
            : ToLink(linkEntity);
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
            context.UserAccounts.Add(ToEntity(command.ProposedAccount));
        }

        context.ExternalIdentities.Add(ToEntity(command.ProposedLink));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new CreateOrLinkIdentityResult(
            AccountLinkDecision.Allowed,
            accountCreated,
            account,
            command.ProposedLink);
    }

    private static UserAccount ToAccount(UserAccountEntity value)
    {
        var account = new UserAccount(
            value.SchemaVersion,
            value.Id,
            (UserAccountStatus)value.Status,
            value.CreatedAt,
            value.UpdatedAt);
        IdentityContractValidator.Validate(account);
        return account;
    }

    private static AccountIdentityLink ToLink(ExternalIdentityEntity value)
    {
        if (!Uri.TryCreate(value.Issuer, UriKind.Absolute, out var issuer))
        {
            throw new InvalidOperationException("Persisted identity data is invalid.");
        }

        var link = new AccountIdentityLink(
            value.SchemaVersion,
            value.Id,
            value.UserAccountId,
            new ExternalIdentityKey(value.SchemaVersion, issuer, value.Subject),
            value.CreatedAt);
        AccountSessionContractValidator.Validate(link);
        return link;
    }

    private static UserAccountEntity ToEntity(UserAccount value) =>
        new()
        {
            Id = value.Id,
            SchemaVersion = value.Version,
            Status = (int)value.Status,
            SecurityVersion = 0,
            CreatedAt = value.CreatedAt,
            UpdatedAt = value.UpdatedAt,
            Revision = 0,
        };

    private static ExternalIdentityEntity ToEntity(AccountIdentityLink value) =>
        new()
        {
            Id = value.Id,
            SchemaVersion = value.Version,
            UserAccountId = value.UserAccountId,
            Issuer = value.IdentityKey.Issuer.OriginalString,
            Subject = value.IdentityKey.Subject,
            CreatedAt = value.CreatedAt,
            Revision = 0,
        };
}
