namespace KeyDeckStudio.Identity;

/// <summary>Pure fail-closed decisions for linking and unlinking external identities.</summary>
public static class AccountLinkingPolicies
{
    private const int MaximumIdentityLinksPerAccount = 16;

    /// <summary>Evaluates a link request without using email as identity evidence.</summary>
    /// <param name="account">The requesting account.</param>
    /// <param name="request">The validated link request.</param>
    /// <param name="existingLink">An atomic lookup result for the exact issuer and subject.</param>
    /// <returns>The deterministic decision.</returns>
    public static AccountLinkDecision EvaluateLink(
        UserAccount account,
        AccountLinkRequest request,
        AccountIdentityLink? existingLink)
    {
        IdentityContractValidator.Validate(account);
        AccountSessionContractValidator.Validate(request);
        if (existingLink is not null)
        {
            AccountSessionContractValidator.Validate(existingLink);
        }

        if (account.Id != request.UserAccountId || account.Status != UserAccountStatus.Active)
        {
            return AccountLinkDecision.AccountUnavailable;
        }

        if (!AccountSessionContractValidator.IsRecentlyAuthenticated(request.AuthenticatedAt, request.RequestedAt))
        {
            return AccountLinkDecision.RecentAuthenticationRequired;
        }

        if (existingLink is null)
        {
            return AccountLinkDecision.Allowed;
        }

        if (!IdentityKeysMatch(existingLink.IdentityKey, request.IdentityKey))
        {
            throw new ArgumentException("Existing-link lookup must target the requested issuer and subject.", nameof(existingLink));
        }

        return existingLink.UserAccountId == request.UserAccountId
            ? AccountLinkDecision.AlreadyLinked
            : AccountLinkDecision.LinkedToDifferentAccount;
    }

    /// <summary>Evaluates an unlink request and preserves at least one identity.</summary>
    /// <param name="account">The requesting account.</param>
    /// <param name="request">The validated unlink request.</param>
    /// <param name="accountLinks">All usable external identities for the account.</param>
    /// <returns>The deterministic decision.</returns>
    public static AccountUnlinkDecision EvaluateUnlink(
        UserAccount account,
        AccountUnlinkRequest request,
        IReadOnlyList<AccountIdentityLink> accountLinks)
    {
        IdentityContractValidator.Validate(account);
        AccountSessionContractValidator.Validate(request);
        ArgumentNullException.ThrowIfNull(accountLinks);
        if (accountLinks.Count > MaximumIdentityLinksPerAccount)
        {
            throw new ArgumentException("Identity-link input exceeds the bounded policy limit.", nameof(accountLinks));
        }

        var linkIds = new HashSet<Guid>();
        var validatedLinks = new List<AccountIdentityLink>(accountLinks.Count);
        foreach (var link in accountLinks)
        {
            AccountSessionContractValidator.Validate(link);
            if (link.UserAccountId != request.UserAccountId ||
                !linkIds.Add(link.Id) ||
                validatedLinks.Any(existing => IdentityKeysMatch(existing.IdentityKey, link.IdentityKey)))
            {
                throw new ArgumentException("Identity-link input contains another account or a duplicate identity.", nameof(accountLinks));
            }

            validatedLinks.Add(link);
        }

        if (account.Id != request.UserAccountId || account.Status != UserAccountStatus.Active)
        {
            return AccountUnlinkDecision.AccountUnavailable;
        }

        if (!AccountSessionContractValidator.IsRecentlyAuthenticated(request.AuthenticatedAt, request.RequestedAt))
        {
            return AccountUnlinkDecision.RecentAuthenticationRequired;
        }

        if (!accountLinks.Any(link => link.Id == request.IdentityLinkId))
        {
            return AccountUnlinkDecision.IdentityNotOwned;
        }

        return accountLinks.Count == 1
            ? AccountUnlinkDecision.WouldRemoveFinalIdentity
            : AccountUnlinkDecision.Allowed;
    }

    private static bool IdentityKeysMatch(ExternalIdentityKey left, ExternalIdentityKey right) =>
        string.Equals(left.Issuer.OriginalString, right.Issuer.OriginalString, StringComparison.Ordinal) &&
        string.Equals(left.Subject, right.Subject, StringComparison.Ordinal);
}
