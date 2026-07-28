namespace KeyDeckStudio.Identity;

/// <summary>
/// Narrow exact-account security-state read required by access-token issuance.
/// </summary>
internal interface IAuthenticatedAccountSecurityStateReader
{
    ValueTask<AccountSecurityState?> GetAsync(
        Guid userAccountId,
        CancellationToken cancellationToken);
}
