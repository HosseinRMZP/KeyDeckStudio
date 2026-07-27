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
    private readonly IEmailPasswordHasher passwordHasher;
    private readonly IEmailAccountRegistrationWriter writer;

    internal EmailAccountRegistrationCoordinator(
        IEmailPasswordHasher passwordHasher,
        IEmailAccountRegistrationWriter writer)
    {
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(writer);
        this.passwordHasher = passwordHasher;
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

            EmailPasswordCredentialReference? passwordReference;
            try
            {
                passwordReference = await passwordHasher.CreateAsync(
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

            if (passwordReference is null)
            {
                return Unavailable(request.Context);
            }

            try
            {
                EmailAuthenticationContractPolicy.Validate(passwordReference);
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
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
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

            var accepted = EmailAuthenticationContractPolicy.CreatePublicResult(
                request.Context,
                EmailAuthenticationOperation.Register,
                internalSucceeded: true);
            return status switch
            {
                EmailAccountRegistrationWriteStatus.Registered or
                    EmailAccountRegistrationWriteStatus.AlreadyApplied =>
                    new(status, request.ProposedAccountId, accepted),
                EmailAccountRegistrationWriteStatus.AddressUnavailable =>
                    new(status, null, accepted),
                _ => Unavailable(request.Context),
            };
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
