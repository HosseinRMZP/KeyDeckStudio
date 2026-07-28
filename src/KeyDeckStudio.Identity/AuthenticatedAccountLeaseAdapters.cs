namespace KeyDeckStudio.Identity;

/// <summary>
/// Converts already accepted email or external-identity outcomes into the
/// common owned account boundary without exposing rejection detail.
/// </summary>
internal static class AuthenticatedAccountLeaseAdapters
{
    internal static async ValueTask<IAuthenticatedAccountLease?> FromEmailAsync(
        EmailSignInResult signIn,
        DateTimeOffset authenticatedAt,
        IEmailSignInAccountReader accountReader,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(accountReader);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsValidAuthenticationTime(authenticatedAt) ||
            signIn.Status != EmailSignInStatus.Authenticated ||
            signIn.UserAccountId is not { } accountId ||
            accountId == Guid.Empty ||
            signIn.PublicResult is null ||
            signIn.PublicResult.Version !=
                IdentityContractValidator.CurrentVersion ||
            signIn.PublicResult.RequestId == Guid.Empty ||
            signIn.PublicResult.Outcome != IdentityPublicOutcome.Accepted ||
            signIn.PublicResult.ErrorCode is not null)
        {
            return null;
        }

        UserAccount? account;
        try
        {
            account = await accountReader.FindByIdAsync(
                accountId,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }

        return TryCreate(account, accountId, authenticatedAt);
    }

    internal static IAuthenticatedAccountLease? FromExternalIdentity(
        CreateOrLinkIdentityResult result,
        DateTimeOffset authenticatedAt)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!IsValidAuthenticationTime(authenticatedAt) ||
            result.Decision is not (
                AccountLinkDecision.Allowed or
                AccountLinkDecision.AlreadyLinked) ||
            result.Account is null ||
            result.Link is null)
        {
            return null;
        }

        try
        {
            IdentityContractValidator.Validate(result.Account);
            AccountSessionContractValidator.Validate(result.Link);
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (result.Link.UserAccountId != result.Account.Id ||
            result.Link.CreatedAt > authenticatedAt)
        {
            return null;
        }

        return TryCreate(
            result.Account,
            result.Link.UserAccountId,
            authenticatedAt);
    }

    private static OwnedLease? TryCreate(
        UserAccount? account,
        Guid expectedAccountId,
        DateTimeOffset authenticatedAt)
    {
        if (account is null)
        {
            return null;
        }

        try
        {
            IdentityContractValidator.Validate(account);
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (account.Id != expectedAccountId ||
            account.Status != UserAccountStatus.Active ||
            account.CreatedAt > authenticatedAt ||
            account.UpdatedAt > authenticatedAt)
        {
            return null;
        }

        return new OwnedLease(account, authenticatedAt);
    }

    private static bool IsValidAuthenticationTime(DateTimeOffset value) =>
        value.Offset == TimeSpan.Zero &&
        value >= DateTimeOffset.UnixEpoch;

    private sealed class OwnedLease(
        UserAccount account,
        DateTimeOffset authenticatedAt) : IAuthenticatedAccountLease
    {
        private UserAccount? ownedAccount = account;

        public UserAccount Account =>
            Volatile.Read(ref ownedAccount) ??
            throw new ObjectDisposedException(nameof(OwnedLease));

        public DateTimeOffset AuthenticatedAt { get; } = authenticatedAt;

        public ValueTask DisposeAsync()
        {
            Interlocked.Exchange(ref ownedAccount, null);
            return ValueTask.CompletedTask;
        }

        public override string ToString() =>
            $"{nameof(OwnedLease)} {{ Account = " +
            $"{(Volatile.Read(ref ownedAccount) is null ? "[MISSING]" : "[REDACTED]")}, " +
            $"AuthenticatedAt = {AuthenticatedAt:O} }}";
    }
}
