namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailCredentialRepositoryTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ConcurrentExactRegistrationHasOneMutation()
    {
        var repository = new InMemoryEmailCredentialRepository();
        var command = Register();
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => repository.RegisterAsync(
                command,
                CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status == EmailCredentialTransitionStatus.Registered);
        Assert.Equal(
            31,
            results.Count(result =>
                result.Status == EmailCredentialTransitionStatus.AlreadyApplied));
    }

    [Fact]
    public async Task ConcurrentAddressCollisionHasOneWinnerWithoutDisclosure()
    {
        var repository = new InMemoryEmailCredentialRepository();
        var commands = Enumerable.Range(0, 32)
            .Select(_ => Register())
            .ToArray();
        var results = await Task.WhenAll(
            commands.Select(command =>
                repository.RegisterAsync(
                    command,
                    CancellationToken.None).AsTask()));

        Assert.Single(
            results,
            result => result.Status == EmailCredentialTransitionStatus.Registered);
        Assert.Equal(
            31,
            results.Count(result =>
                result.Status ==
                    EmailCredentialTransitionStatus.AddressAlreadyRegistered));
        Assert.All(
            results,
            result => Assert.Equal(
                IdentityPublicOutcome.Accepted,
                result.ToPublicResult(Guid.NewGuid()).Outcome));
    }

    [Fact]
    public async Task CanonicalLookupReturnsOnlyExactAggregate()
    {
        var repository = new InMemoryEmailCredentialRepository();
        var command = Register();
        await repository.RegisterAsync(command, CancellationToken.None);

        var found = await repository.FindByAddressAsync(
            command.Address,
            CancellationToken.None);
        var missing = await repository.FindByAddressAsync(
            new CanonicalEmailAddress(1, "other@example.com"),
            CancellationToken.None);

        Assert.Equal(command.CredentialId, found!.Credential.Id);
        Assert.Null(missing);
    }

    [Fact]
    public async Task OnlyOneActiveProofPerCredentialAndPurposeIsStored()
    {
        var (repository, aggregate) = await Registered();
        var first = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x44);
        var second = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x55);
        var recovery = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.RecoverPassword,
            0x66);

        Assert.True(await repository.TryAddProofAsync(first, CancellationToken.None));
        Assert.False(await repository.TryAddProofAsync(second, CancellationToken.None));
        Assert.True(await repository.TryAddProofAsync(recovery, CancellationToken.None));
    }

    [Fact]
    public async Task ConcurrentProofConsumptionHasOneMutationAndExactReplays()
    {
        var (repository, aggregate) = await Registered();
        var proof = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x44);
        Assert.True(await repository.TryAddProofAsync(proof, CancellationToken.None));
        var command = Consume(aggregate, proof);
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => repository.VerifyAddressAsync(
                command,
                CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result =>
                result.Status == EmailCredentialTransitionStatus.AddressVerified);
        Assert.Equal(
            31,
            results.Count(result =>
                result.Status == EmailCredentialTransitionStatus.AlreadyApplied));
    }

    [Fact]
    public async Task WrongProofDoesNotConsumeValidProof()
    {
        var (repository, aggregate) = await Registered();
        var proof = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x44);
        await repository.TryAddProofAsync(proof, CancellationToken.None);
        var command = Consume(aggregate, proof);

        var rejected = await repository.VerifyAddressAsync(
            command with { PresentedTokenHash = Hash(0x55) },
            CancellationToken.None);
        var accepted = await repository.VerifyAddressAsync(
            command,
            CancellationToken.None);

        Assert.Equal(
            EmailCredentialTransitionStatus.ProofRejected,
            rejected.Status);
        Assert.Equal(
            EmailCredentialTransitionStatus.AddressVerified,
            accepted.Status);
    }

    [Fact]
    public async Task StaleRevisionDoesNotMutateStoredCredentialOrProof()
    {
        var (repository, aggregate) = await Registered();
        var proof = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x44);
        await repository.TryAddProofAsync(proof, CancellationToken.None);
        var command = Consume(aggregate, proof);

        var stale = await repository.VerifyAddressAsync(
            command with { ExpectedRevision = aggregate.Revision + 1 },
            CancellationToken.None);
        var accepted = await repository.VerifyAddressAsync(
            command,
            CancellationToken.None);

        Assert.Equal(
            EmailCredentialTransitionStatus.StaleRevision,
            stale.Status);
        Assert.Equal(
            EmailCredentialTransitionStatus.AddressVerified,
            accepted.Status);
    }

    [Fact]
    public async Task VerifiedCredentialCanAtomicallyReplaceOpaquePassword()
    {
        var (repository, registered) = await Registered();
        var verificationProof = Proof(
            registered,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x44);
        await repository.TryAddProofAsync(
            verificationProof,
            CancellationToken.None);
        var verified = (await repository.VerifyAddressAsync(
            Consume(registered, verificationProof),
            CancellationToken.None)).Aggregate!;
        var recoveryProof = Proof(
            verified,
            EmailAuthenticationProofPurpose.RecoverPassword,
            0x55);
        await repository.TryAddProofAsync(
            recoveryProof,
            CancellationToken.None);
        var replacement = Reference();

        var recovered = await repository.RecoverPasswordAsync(
            Consume(verified, recoveryProof) with
            {
                ReplacementPasswordReference = replacement,
            },
            CancellationToken.None);

        Assert.Equal(
            EmailCredentialTransitionStatus.PasswordReplaced,
            recovered.Status);
        Assert.Equal(
            replacement,
            recovered.Aggregate!.Credential.PasswordReference);
        Assert.Equal(
            recoveryProof.Token.CreatedAt.AddMinutes(1),
            recovered.Proof!.Token.ConsumedAt);
    }

    [Fact]
    public async Task CancellationOccursBeforeEveryMutation()
    {
        var repository = new InMemoryEmailCredentialRepository();
        var command = Register();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await repository.RegisterAsync(
                command,
                cancellation.Token));
        var result = await repository.RegisterAsync(
            command,
            CancellationToken.None);

        Assert.Equal(EmailCredentialTransitionStatus.Registered, result.Status);
        var aggregate = result.Aggregate!;
        var proof = Proof(
            aggregate,
            EmailAuthenticationProofPurpose.VerifyAddress,
            0x44);
        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await repository.TryAddProofAsync(
                proof,
                cancellation.Token));
        Assert.True(await repository.TryAddProofAsync(
            proof,
            CancellationToken.None));
        var consume = Consume(aggregate, proof);
        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await repository.VerifyAddressAsync(
                consume,
                cancellation.Token));
        Assert.Equal(
            EmailCredentialTransitionStatus.AddressVerified,
            (await repository.VerifyAddressAsync(
                consume,
                CancellationToken.None)).Status);
    }

    private static async Task<(
        InMemoryEmailCredentialRepository Repository,
        EmailCredentialAggregate Aggregate)> Registered()
    {
        var repository = new InMemoryEmailCredentialRepository();
        var result = await repository.RegisterAsync(
            Register(),
            CancellationToken.None);
        return (repository, result.Aggregate!);
    }

    private static RegisterEmailCredentialCommand Register() =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CanonicalEmailAddress(1, "user@example.com"),
            Reference(),
            Now);

    private static EmailAuthenticationProofState Proof(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofPurpose purpose,
        byte hash) =>
        new(
            1,
            purpose,
            new EmailRecoveryTokenState(
                1,
                Guid.NewGuid(),
                aggregate.Credential.Id,
                Hash(hash),
                aggregate.Credential.UpdatedAt,
                aggregate.Credential.UpdatedAt.AddMinutes(30),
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
            proof.Token.CreatedAt.AddMinutes(1),
            null);

    private static EmailPasswordCredentialReference Reference() =>
        new(1, Guid.NewGuid());

    private static string Hash(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
