namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailAuthenticationTransitionsTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void RegistrationCreatesUnverifiedRevisionOne()
    {
        var command = Register();

        var result = EmailAuthenticationTransitions.Register(command, null);

        Assert.Equal(EmailCredentialTransitionStatus.Registered, result.Status);
        Assert.Equal(1, result.Aggregate!.Revision);
        Assert.Null(result.Aggregate.Credential.AddressVerifiedAt);
        Assert.Equal(command.PasswordReference, result.Aggregate.Credential.PasswordReference);
    }

    [Fact]
    public void ExactRegistrationReplayIsIdempotent()
    {
        var command = Register();
        var first = EmailAuthenticationTransitions.Register(command, null);

        var replay = EmailAuthenticationTransitions.Register(
            command,
            first.Aggregate);
        var collision = EmailAuthenticationTransitions.Register(
            command with { CredentialId = Guid.NewGuid() },
            first.Aggregate);

        Assert.Equal(EmailCredentialTransitionStatus.AlreadyApplied, replay.Status);
        Assert.Equal(
            EmailCredentialTransitionStatus.AddressAlreadyRegistered,
            collision.Status);
        Assert.Null(collision.Aggregate);
        Assert.Equal(
            IdentityPublicOutcome.Accepted,
            collision.ToPublicResult(Guid.NewGuid()).Outcome);
    }

    [Fact]
    public void VerificationConsumesExactProofAndIncrementsRevision()
    {
        var aggregate = Aggregate();
        var proof = Proof(aggregate, EmailAuthenticationProofPurpose.VerifyAddress);
        var command = Consume(aggregate, proof);

        var result = EmailAuthenticationTransitions.VerifyAddress(
            aggregate,
            proof,
            command);

        Assert.Equal(
            EmailCredentialTransitionStatus.AddressVerified,
            result.Status);
        Assert.Equal(aggregate.Revision + 1, result.Aggregate!.Revision);
        Assert.Equal(command.ConsumedAt, result.Aggregate.Credential.AddressVerifiedAt);
        Assert.Equal(command.ConsumedAt, result.Proof!.Token.ConsumedAt);
    }

    [Fact]
    public void VerificationReplayIsIdempotent()
    {
        var aggregate = Aggregate();
        var proof = Proof(aggregate, EmailAuthenticationProofPurpose.VerifyAddress);
        var command = Consume(aggregate, proof);
        var first = EmailAuthenticationTransitions.VerifyAddress(
            aggregate,
            proof,
            command);

        var replay = EmailAuthenticationTransitions.VerifyAddress(
            first.Aggregate!,
            first.Proof!,
            command);
        var wrongProofReplay = EmailAuthenticationTransitions.VerifyAddress(
            first.Aggregate!,
            first.Proof!,
            command with { PresentedTokenHash = Hash(0x66) });

        Assert.Equal(EmailCredentialTransitionStatus.AlreadyApplied, replay.Status);
        Assert.NotEqual(
            EmailCredentialTransitionStatus.AlreadyApplied,
            wrongProofReplay.Status);
    }

    [Theory]
    [InlineData(InvalidProof.WrongHash)]
    [InlineData(InvalidProof.Expired)]
    [InlineData(InvalidProof.Consumed)]
    public void InvalidVerificationProofFailsClosed(InvalidProof invalid)
    {
        var aggregate = Aggregate();
        var proof = Proof(aggregate, EmailAuthenticationProofPurpose.VerifyAddress);
        var command = Consume(aggregate, proof);
        switch (invalid)
        {
            case InvalidProof.WrongHash:
                command = command with { PresentedTokenHash = Hash(0x66) };
                break;
            case InvalidProof.Expired:
                command = command with { ConsumedAt = proof.Token.ExpiresAt };
                break;
            case InvalidProof.Consumed:
                proof = proof with
                {
                    Token = proof.Token with { ConsumedAt = Now.AddMinutes(1) },
                };
                break;
        }

        var result = EmailAuthenticationTransitions.VerifyAddress(
            aggregate,
            proof,
            command);

        Assert.Equal(EmailCredentialTransitionStatus.ProofRejected, result.Status);
        Assert.Null(result.Aggregate);
    }

    [Fact]
    public void PurposeAndOwnershipCannotBeCrossed()
    {
        var aggregate = Aggregate();
        var recovery = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.RecoverPassword);
        var foreign = recovery with
        {
            Token = recovery.Token with { EmailCredentialId = Guid.NewGuid() },
        };

        Assert.Equal(
            EmailCredentialTransitionStatus.InvalidState,
            EmailAuthenticationTransitions.VerifyAddress(
                aggregate,
                recovery,
                Consume(aggregate, recovery)).Status);
        Assert.Equal(
            EmailCredentialTransitionStatus.InvalidState,
            EmailAuthenticationTransitions.RecoverPassword(
                aggregate,
                foreign,
                Consume(aggregate, foreign) with
                {
                    ReplacementPasswordReference = Reference(),
                }).Status);
    }

    [Fact]
    public void RecoveryRequiresVerifiedAddressAndNewOpaqueReference()
    {
        var unverified = Aggregate();
        var verified = unverified with
        {
            Credential = unverified.Credential with
            {
                AddressVerifiedAt = Now,
                UpdatedAt = Now,
            },
            Revision = 2,
        };
        var proof = Proof(
            verified,
            EmailAuthenticationProofPurpose.RecoverPassword);
        var replacement = Reference();
        var command = Consume(verified, proof) with
        {
            ReplacementPasswordReference = replacement,
        };

        var rejected = EmailAuthenticationTransitions.RecoverPassword(
            unverified,
            Proof(unverified, EmailAuthenticationProofPurpose.RecoverPassword),
            Consume(
                unverified,
                Proof(unverified, EmailAuthenticationProofPurpose.RecoverPassword)) with
            {
                ReplacementPasswordReference = replacement,
            });
        var result = EmailAuthenticationTransitions.RecoverPassword(
            verified,
            proof,
            command);

        Assert.Equal(EmailCredentialTransitionStatus.InvalidState, rejected.Status);
        Assert.Equal(EmailCredentialTransitionStatus.PasswordReplaced, result.Status);
        Assert.Equal(replacement, result.Aggregate!.Credential.PasswordReference);
        Assert.Equal(command.ConsumedAt, result.Proof!.Token.ConsumedAt);
    }

    [Fact]
    public void StaleRevisionDoesNotConsumeProof()
    {
        var aggregate = Aggregate();
        var proof = Proof(aggregate, EmailAuthenticationProofPurpose.VerifyAddress);

        var result = EmailAuthenticationTransitions.VerifyAddress(
            aggregate,
            proof,
            Consume(aggregate, proof) with
            {
                ExpectedRevision = aggregate.Revision + 1,
            });

        Assert.Equal(EmailCredentialTransitionStatus.StaleRevision, result.Status);
        Assert.Null(result.Proof);
    }

    [Fact]
    public void TransitionDiagnosticsAndPublicFailureAreGeneric()
    {
        var aggregate = Aggregate();
        var proof = Proof(aggregate, EmailAuthenticationProofPurpose.VerifyAddress);
        var failure = EmailAuthenticationTransitions.VerifyAddress(
            aggregate,
            proof,
            Consume(aggregate, proof) with
            {
                PresentedTokenHash = Hash(0x66),
            });
        var publicResult = failure.ToPublicResult(Guid.NewGuid());

        Assert.Equal(IdentityPublicOutcome.Rejected, publicResult.Outcome);
        Assert.Equal(
            IdentityPublicErrorCode.AuthenticationFailed,
            publicResult.ErrorCode);
        Assert.DoesNotContain(
            aggregate.Credential.Address.Value,
            failure.ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            proof.Token.TokenHash,
            failure.ToString(),
            StringComparison.Ordinal);
    }

    private static RegisterEmailCredentialCommand Register() =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CanonicalEmailAddress(1, "user@example.com"),
            Reference(),
            Now);

    private static EmailCredentialAggregate Aggregate()
    {
        var result = EmailAuthenticationTransitions.Register(Register(), null);
        return result.Aggregate!;
    }

    private static EmailAuthenticationProofState Proof(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofPurpose purpose) =>
        new(
            1,
            purpose,
            new EmailRecoveryTokenState(
                1,
                Guid.NewGuid(),
                aggregate.Credential.Id,
                Hash(0x44),
                Now,
                Now.AddMinutes(30),
                null));

    private static ConsumeEmailProofCommand Consume(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofState proof) =>
        new(
            1,
            aggregate.Credential.Id,
            proof.Token.Id,
            aggregate.Revision,
            proof.Token.TokenHash,
            Now.AddMinutes(1),
            null);

    private static EmailPasswordCredentialReference Reference() =>
        new(1, Guid.NewGuid());

    private static string Hash(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public enum InvalidProof
    {
        WrongHash,
        Expired,
        Consumed,
    }
}
