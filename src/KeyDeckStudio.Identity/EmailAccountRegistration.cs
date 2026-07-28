namespace KeyDeckStudio.Identity;

internal sealed record EmailAccountRegistrationRequest(
    int Version,
    IdentityApiRequestContext Context,
    Guid ProposedAccountId,
    Guid ProposedCredentialId,
    CanonicalEmailAddress Address,
    DateTimeOffset RegisteredAt);

internal sealed record EmailAccountRegistrationCommand(
    int Version,
    UserAccount ProposedAccount,
    RegisterEmailCredentialCommand Credential);

internal enum EmailAccountRegistrationWriteStatus
{
    Registered = 0,
    AlreadyApplied = 1,
    AddressUnavailable = 2,
    Unavailable = 3,
}

internal interface IEmailAccountRegistrationWriter
{
    ValueTask<EmailAccountRegistrationWriteStatus> RegisterAsync(
        EmailAccountRegistrationCommand command,
        CancellationToken cancellationToken);
}

internal sealed record EmailAccountRegistrationResult(
    EmailAccountRegistrationWriteStatus Status,
    Guid? UserAccountId,
    IdentityPublicResult PublicResult)
{
    public override string ToString() =>
        $"{nameof(EmailAccountRegistrationResult)} {{ Status = {Status}, " +
        $"UserAccountId = {(UserAccountId.HasValue ? "[REDACTED]" : "[MISSING]")} }}";
}

internal static class EmailAccountRegistrationPolicy
{
    internal static void Validate(EmailAccountRegistrationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateVersion(request.Version);
        EmailAuthenticationContractPolicy.CreatePublicResult(
            request.Context,
            EmailAuthenticationOperation.Register,
            internalSucceeded: false);
        ValidateId(request.ProposedAccountId, nameof(request.ProposedAccountId));
        ValidateId(request.ProposedCredentialId, nameof(request.ProposedCredentialId));
        EmailAuthenticationContractPolicy.Validate(request.Address);
        ValidateUtc(request.RegisteredAt, nameof(request.RegisteredAt));
    }

    internal static void Validate(EmailAccountRegistrationCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateVersion(command.Version);
        IdentityContractValidator.Validate(command.ProposedAccount);
        EmailAuthenticationTransitions.Validate(command.Credential);
        if (command.ProposedAccount.Id != command.Credential.UserAccountId ||
            command.ProposedAccount.CreatedAt != command.Credential.RegisteredAt ||
            command.ProposedAccount.UpdatedAt != command.Credential.RegisteredAt)
        {
            throw new ArgumentException(
                "Account and email credential registration must describe one atomic state.",
                nameof(command));
        }
    }

    private static void ValidateVersion(int version)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            version,
            IdentityContractValidator.CurrentVersion);
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}

/// <summary>
/// Unregistered coordinator that prepares one atomic account-plus-email registration.
/// </summary>
internal sealed class EmailAccountRegistrationCoordinator
{
    private readonly IEmailPasswordCredentialLeaseFactory passwordLeaseFactory;
    private readonly IEmailAccountRegistrationWriter writer;

    internal EmailAccountRegistrationCoordinator(
        IEmailPasswordCredentialLeaseFactory passwordLeaseFactory,
        IEmailAccountRegistrationWriter writer)
    {
        ArgumentNullException.ThrowIfNull(passwordLeaseFactory);
        ArgumentNullException.ThrowIfNull(writer);
        this.passwordLeaseFactory = passwordLeaseFactory;
        this.writer = writer;
    }

    internal async ValueTask<EmailAccountRegistrationResult> RegisterAsync(
        EmailAuthenticationPrerequisites prerequisites,
        EmailAccountRegistrationRequest request,
        IEmailPasswordSecret ownedPassword,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ownedPassword);
        using (ownedPassword)
        {
            EmailAccountRegistrationPolicy.Validate(request);
            EmailAuthenticationContractPolicy.Validate(ownedPassword);
            var admission = EmailAuthenticationContractPolicy.Evaluate(
                prerequisites,
                EmailAuthenticationOperation.Register);
            cancellationToken.ThrowIfCancellationRequested();
            if (!admission.Allowed)
            {
                return Unavailable(request.Context);
            }

            IEmailPasswordCredentialLease? passwordLease;
            try
            {
                passwordLease = await passwordLeaseFactory.CreateAsync(
                    ownedPassword,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Unavailable(request.Context);
            }

            if (passwordLease is null)
            {
                return Unavailable(request.Context);
            }

            await using (passwordLease.ConfigureAwait(false))
            {
                EmailPasswordCredentialReference passwordReference;
                try
                {
                    passwordReference =
                        EmailPasswordCredentialLeasePolicy.Validate(passwordLease);
                }
                catch (ArgumentException)
                {
                    return Unavailable(request.Context);
                }

                var account = new UserAccount(
                    IdentityContractValidator.CurrentVersion,
                    request.ProposedAccountId,
                    UserAccountStatus.Active,
                    request.RegisteredAt,
                    request.RegisteredAt);
                var command = new EmailAccountRegistrationCommand(
                    IdentityContractValidator.CurrentVersion,
                    account,
                    new RegisterEmailCredentialCommand(
                        IdentityContractValidator.CurrentVersion,
                        request.ProposedCredentialId,
                        request.ProposedAccountId,
                        request.Address,
                        passwordReference,
                        request.RegisteredAt));
                EmailAccountRegistrationPolicy.Validate(command);

                EmailAccountRegistrationWriteStatus status;
                try
                {
                    status = await writer.RegisterAsync(
                        command,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (
                    cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    return Unavailable(request.Context);
                }

                if (!Enum.IsDefined(status) ||
                    status == EmailAccountRegistrationWriteStatus.Unavailable)
                {
                    return Unavailable(request.Context);
                }

                var accepted =
                    EmailAuthenticationContractPolicy.CreatePublicResult(
                        request.Context,
                        EmailAuthenticationOperation.Register,
                        internalSucceeded: true);
                if (status is EmailAccountRegistrationWriteStatus.Registered or
                    EmailAccountRegistrationWriteStatus.AlreadyApplied)
                {
                    passwordLease.Commit();
                    return new(status, request.ProposedAccountId, accepted);
                }

                return status == EmailAccountRegistrationWriteStatus.AddressUnavailable
                    ? new(status, null, accepted)
                    : Unavailable(request.Context);
            }
        }
    }

    private static EmailAccountRegistrationResult Unavailable(
        IdentityApiRequestContext context) =>
        new(
            EmailAccountRegistrationWriteStatus.Unavailable,
            null,
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                context.RequestId,
                IdentityPublicOutcome.Rejected,
                IdentityPublicErrorCode.TemporarilyUnavailable));
}
