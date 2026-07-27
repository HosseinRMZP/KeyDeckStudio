namespace KeyDeckStudio.Identity;

/// <summary>Minimal account lookup required by the disabled email sign-in flow.</summary>
internal interface IEmailSignInAccountReader
{
    ValueTask<UserAccount?> FindByIdAsync(
        Guid userAccountId,
        CancellationToken cancellationToken);
}

/// <summary>Closed internal outcomes that never identify a rejected account.</summary>
internal enum EmailSignInStatus
{
    Authenticated = 0,
    Rejected = 1,
    Unavailable = 2,
}

/// <summary>Redacted result carrying an account ID only after complete authentication.</summary>
internal sealed record EmailSignInResult(
    EmailSignInStatus Status,
    Guid? UserAccountId,
    IdentityPublicResult PublicResult)
{
    public override string ToString() =>
        $"{nameof(EmailSignInResult)} {{ Status = {Status}, " +
        $"UserAccountId = {(UserAccountId.HasValue ? "[REDACTED]" : "[MISSING]")} }}";
}

/// <summary>
/// Unregistered email sign-in coordinator over canonical lookup and opaque verification.
/// </summary>
internal sealed class EmailSignInCoordinator
{
    private readonly IEmailCredentialRepository credentialRepository;
    private readonly IEmailSignInAccountReader accountReader;
    private readonly IEmailPasswordVerifier passwordVerifier;

    internal EmailSignInCoordinator(
        IEmailCredentialRepository credentialRepository,
        IEmailSignInAccountReader accountReader,
        IEmailPasswordVerifier passwordVerifier)
    {
        ArgumentNullException.ThrowIfNull(credentialRepository);
        ArgumentNullException.ThrowIfNull(accountReader);
        ArgumentNullException.ThrowIfNull(passwordVerifier);
        this.credentialRepository = credentialRepository;
        this.accountReader = accountReader;
        this.passwordVerifier = passwordVerifier;
    }

    internal async ValueTask<EmailSignInResult> SignInAsync(
        EmailAuthenticationPrerequisites prerequisites,
        IdentityApiRequestContext context,
        CanonicalEmailAddress address,
        IEmailPasswordSecret ownedCandidate,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ownedCandidate);
        using (ownedCandidate)
        {
            EmailAuthenticationContractPolicy.Validate(address);
            EmailAuthenticationContractPolicy.Validate(ownedCandidate);
            var admission = EmailAuthenticationContractPolicy.Evaluate(
                prerequisites,
                EmailAuthenticationOperation.SignIn);
            var failure = EmailAuthenticationContractPolicy.CreatePublicResult(
                context,
                EmailAuthenticationOperation.SignIn,
                internalSucceeded: false);

            cancellationToken.ThrowIfCancellationRequested();
            if (!admission.Allowed)
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            EmailCredentialAggregate? aggregate;
            try
            {
                aggregate = await credentialRepository.FindByAddressAsync(
                    address,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            if (aggregate is null)
            {
                return Result(EmailSignInStatus.Rejected, null, failure);
            }

            try
            {
                EmailAuthenticationTransitions.Validate(aggregate);
            }
            catch (ArgumentException)
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            if (aggregate.Credential.Address != address ||
                !aggregate.Credential.AddressVerifiedAt.HasValue)
            {
                return Result(EmailSignInStatus.Rejected, null, failure);
            }

            EmailPasswordVerificationStatus verification;
            try
            {
                verification = await passwordVerifier.VerifyAsync(
                    aggregate.Credential.PasswordReference,
                    ownedCandidate,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            if (!Enum.IsDefined(verification) ||
                verification == EmailPasswordVerificationStatus.Unavailable)
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            if (verification != EmailPasswordVerificationStatus.Verified)
            {
                return Result(EmailSignInStatus.Rejected, null, failure);
            }

            UserAccount? account;
            try
            {
                account = await accountReader.FindByIdAsync(
                    aggregate.Credential.UserAccountId,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            if (account is null)
            {
                return Result(EmailSignInStatus.Rejected, null, failure);
            }

            try
            {
                IdentityContractValidator.Validate(account);
            }
            catch (ArgumentException)
            {
                return Result(EmailSignInStatus.Unavailable, null, failure);
            }

            if (account.Id != aggregate.Credential.UserAccountId ||
                account.Status != UserAccountStatus.Active)
            {
                return Result(EmailSignInStatus.Rejected, null, failure);
            }

            return Result(
                EmailSignInStatus.Authenticated,
                account.Id,
                EmailAuthenticationContractPolicy.CreatePublicResult(
                    context,
                    EmailAuthenticationOperation.SignIn,
                    internalSucceeded: true));
        }
    }

    private static EmailSignInResult Result(
        EmailSignInStatus status,
        Guid? userAccountId,
        IdentityPublicResult publicResult) =>
        new(status, userAccountId, publicResult);
}
