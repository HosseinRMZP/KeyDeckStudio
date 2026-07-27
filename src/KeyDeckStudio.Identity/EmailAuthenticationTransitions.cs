using System.Security.Cryptography;

namespace KeyDeckStudio.Identity;

internal enum EmailAuthenticationProofPurpose
{
    VerifyAddress = 0,
    RecoverPassword = 1,
}

internal sealed record EmailAuthenticationProofState(
    int Version,
    EmailAuthenticationProofPurpose Purpose,
    EmailRecoveryTokenState Token);

internal sealed record EmailCredentialAggregate(
    EmailCredentialState Credential,
    long Revision);

internal sealed record RegisterEmailCredentialCommand(
    int Version,
    Guid CredentialId,
    Guid UserAccountId,
    CanonicalEmailAddress Address,
    EmailPasswordCredentialReference PasswordReference,
    DateTimeOffset RegisteredAt);

internal sealed record ConsumeEmailProofCommand(
    int Version,
    Guid CredentialId,
    Guid ProofId,
    long ExpectedRevision,
    string PresentedTokenHash,
    DateTimeOffset ConsumedAt,
    EmailPasswordCredentialReference? ReplacementPasswordReference);

internal enum EmailCredentialTransitionStatus
{
    Registered = 0,
    AddressVerified = 1,
    PasswordReplaced = 2,
    AlreadyApplied = 3,
    AddressAlreadyRegistered = 4,
    StaleRevision = 5,
    ProofRejected = 6,
    InvalidState = 7,
}

internal sealed record EmailCredentialTransitionResult(
    EmailCredentialTransitionStatus Status,
    EmailCredentialAggregate? Aggregate,
    EmailAuthenticationProofState? Proof)
{
    internal IdentityPublicResult ToPublicResult(Guid requestId)
    {
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException("Request ID cannot be empty.", nameof(requestId));
        }

        var accepted = Status is
            EmailCredentialTransitionStatus.Registered or
            EmailCredentialTransitionStatus.AddressVerified or
            EmailCredentialTransitionStatus.PasswordReplaced or
            EmailCredentialTransitionStatus.AlreadyApplied or
            EmailCredentialTransitionStatus.AddressAlreadyRegistered;
        return accepted
            ? new(1, requestId, IdentityPublicOutcome.Accepted, null)
            : new(
                1,
                requestId,
                IdentityPublicOutcome.Rejected,
                IdentityPublicErrorCode.AuthenticationFailed);
    }
}

internal static class EmailAuthenticationTransitions
{
    internal static EmailCredentialTransitionResult Register(
        RegisterEmailCredentialCommand command,
        EmailCredentialAggregate? existing)
    {
        Validate(command);
        if (existing is not null)
        {
            Validate(existing);
            var exactReplay =
                existing.Revision == 1 &&
                existing.Credential.Id == command.CredentialId &&
                existing.Credential.UserAccountId == command.UserAccountId &&
                existing.Credential.Address == command.Address &&
                existing.Credential.PasswordReference == command.PasswordReference &&
                existing.Credential.CreatedAt == command.RegisteredAt;
            return Result(
                exactReplay
                    ? EmailCredentialTransitionStatus.AlreadyApplied
                    : EmailCredentialTransitionStatus.AddressAlreadyRegistered,
                exactReplay ? existing : null);
        }

        var credential = new EmailCredentialState(
            command.Version,
            command.CredentialId,
            command.UserAccountId,
            command.Address,
            AddressVerifiedAt: null,
            command.PasswordReference,
            command.RegisteredAt,
            command.RegisteredAt);
        var aggregate = new EmailCredentialAggregate(credential, Revision: 1);
        Validate(aggregate);
        return Result(EmailCredentialTransitionStatus.Registered, aggregate);
    }

    internal static EmailCredentialTransitionResult VerifyAddress(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofState proof,
        ConsumeEmailProofCommand command) =>
        Consume(
            aggregate,
            proof,
            command,
            EmailAuthenticationProofPurpose.VerifyAddress);

    internal static EmailCredentialTransitionResult RecoverPassword(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofState proof,
        ConsumeEmailProofCommand command) =>
        Consume(
            aggregate,
            proof,
            command,
            EmailAuthenticationProofPurpose.RecoverPassword);

    private static EmailCredentialTransitionResult Consume(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofState proof,
        ConsumeEmailProofCommand command,
        EmailAuthenticationProofPurpose requiredPurpose)
    {
        Validate(aggregate);
        Validate(proof);
        Validate(command);
        if (aggregate.Credential.Id != command.CredentialId ||
            proof.Token.Id != command.ProofId ||
            proof.Token.EmailCredentialId != command.CredentialId ||
            proof.Purpose != requiredPurpose)
        {
            return Result(EmailCredentialTransitionStatus.InvalidState);
        }

        if (IsExactReplay(aggregate, proof, command, requiredPurpose))
        {
            return Result(
                EmailCredentialTransitionStatus.AlreadyApplied,
                aggregate,
                proof);
        }

        if (aggregate.Revision != command.ExpectedRevision)
        {
            return Result(EmailCredentialTransitionStatus.StaleRevision);
        }

        if (proof.Token.ConsumedAt.HasValue ||
            command.ConsumedAt < aggregate.Credential.UpdatedAt ||
            command.ConsumedAt < proof.Token.CreatedAt ||
            command.ConsumedAt >= proof.Token.ExpiresAt ||
            !FixedTimeEquals(
                proof.Token.TokenHash,
                command.PresentedTokenHash))
        {
            return Result(EmailCredentialTransitionStatus.ProofRejected);
        }

        var replacement = command.ReplacementPasswordReference;
        if (requiredPurpose == EmailAuthenticationProofPurpose.VerifyAddress)
        {
            if (replacement is not null ||
                aggregate.Credential.AddressVerifiedAt.HasValue)
            {
                return Result(EmailCredentialTransitionStatus.InvalidState);
            }
        }
        else
        {
            if (!aggregate.Credential.AddressVerifiedAt.HasValue ||
                replacement is null ||
                replacement == aggregate.Credential.PasswordReference)
            {
                return Result(EmailCredentialTransitionStatus.InvalidState);
            }

            Validate(replacement);
        }

        var credential = requiredPurpose ==
            EmailAuthenticationProofPurpose.VerifyAddress
            ? aggregate.Credential with
            {
                AddressVerifiedAt = command.ConsumedAt,
                UpdatedAt = command.ConsumedAt,
            }
            : aggregate.Credential with
            {
                PasswordReference = replacement!,
                UpdatedAt = command.ConsumedAt,
            };
        var updatedAggregate = new EmailCredentialAggregate(
            credential,
            checked(aggregate.Revision + 1));
        var updatedProof = proof with
        {
            Token = proof.Token with { ConsumedAt = command.ConsumedAt },
        };
        Validate(updatedAggregate);
        Validate(updatedProof);
        return Result(
            requiredPurpose == EmailAuthenticationProofPurpose.VerifyAddress
                ? EmailCredentialTransitionStatus.AddressVerified
                : EmailCredentialTransitionStatus.PasswordReplaced,
            updatedAggregate,
            updatedProof);
    }

    private static bool IsExactReplay(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofState proof,
        ConsumeEmailProofCommand command,
        EmailAuthenticationProofPurpose purpose)
    {
        if (aggregate.Revision != command.ExpectedRevision + 1 ||
            proof.Token.ConsumedAt != command.ConsumedAt ||
            aggregate.Credential.UpdatedAt != command.ConsumedAt ||
            !FixedTimeEquals(
                proof.Token.TokenHash,
                command.PresentedTokenHash))
        {
            return false;
        }

        return purpose == EmailAuthenticationProofPurpose.VerifyAddress
            ? aggregate.Credential.AddressVerifiedAt == command.ConsumedAt &&
                command.ReplacementPasswordReference is null
            : command.ReplacementPasswordReference is not null &&
                aggregate.Credential.PasswordReference ==
                    command.ReplacementPasswordReference;
    }

    internal static void Validate(RegisterEmailCredentialCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateVersion(command.Version);
        ValidateId(command.CredentialId, nameof(command.CredentialId));
        ValidateId(command.UserAccountId, nameof(command.UserAccountId));
        EmailAuthenticationContractPolicy.Validate(command.Address);
        Validate(command.PasswordReference);
        ValidateUtc(command.RegisteredAt, nameof(command.RegisteredAt));
    }

    internal static void Validate(ConsumeEmailProofCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateVersion(command.Version);
        ValidateId(command.CredentialId, nameof(command.CredentialId));
        ValidateId(command.ProofId, nameof(command.ProofId));
        if (command.ExpectedRevision < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(command),
                "Expected revision must be positive.");
        }

        EmailAuthenticationContractPolicy.ValidateCanonicalHash(
            command.PresentedTokenHash);
        ValidateUtc(command.ConsumedAt, nameof(command.ConsumedAt));
    }

    internal static void Validate(EmailCredentialAggregate aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        EmailAuthenticationContractPolicy.Validate(aggregate.Credential);
        if (aggregate.Revision < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aggregate),
                "Aggregate revision must be positive.");
        }
    }

    internal static void Validate(EmailAuthenticationProofState proof)
    {
        ArgumentNullException.ThrowIfNull(proof);
        ValidateVersion(proof.Version);
        if (!Enum.IsDefined(proof.Purpose))
        {
            throw new ArgumentOutOfRangeException(
                nameof(proof),
                "Unknown proof purpose.");
        }

        EmailAuthenticationContractPolicy.Validate(proof.Token);
    }

    private static void Validate(EmailPasswordCredentialReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ValidateVersion(reference.Version);
        ValidateId(reference.ReferenceId, nameof(reference.ReferenceId));
    }

    private static bool FixedTimeEquals(string first, string second)
    {
        Span<byte> firstBytes = stackalloc byte[43];
        Span<byte> secondBytes = stackalloc byte[43];
        for (var index = 0; index < firstBytes.Length; index++)
        {
            firstBytes[index] = (byte)first[index];
            secondBytes[index] = (byte)second[index];
        }

        return CryptographicOperations.FixedTimeEquals(
            firstBytes,
            secondBytes);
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

    private static EmailCredentialTransitionResult Result(
        EmailCredentialTransitionStatus status,
        EmailCredentialAggregate? aggregate = null,
        EmailAuthenticationProofState? proof = null) =>
        new(status, aggregate, proof);
}
