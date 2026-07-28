namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailPasswordRecoveryCompletionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactProofReplacesOpaquePasswordAndDisposesToken()
    {
        var setup = await Setup();
        var replacement = Reference();
        var token = new Token();

        var result = await Coordinator(
            new Hasher(Hash(0x55)),
            setup.Repository).CompleteAsync(
                Enabled(),
                Request(setup, replacement),
                token,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.PasswordReplaced,
            result.Status);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
        Assert.True(token.IsDisposed);
        var stored = await setup.Repository.FindByAddressAsync(
            setup.Aggregate.Credential.Address,
            CancellationToken.None);
        Assert.Equal(replacement, stored!.Credential.PasswordReference);
    }

    [Fact]
    public async Task ConcurrentCompletionHasOneReplacementAndExactReplays()
    {
        var setup = await Setup();
        var request = Request(setup, Reference());
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => Coordinator(
                new Hasher(Hash(0x55)),
                setup.Repository).CompleteAsync(
                    Enabled(),
                    request,
                    new Token(),
                    CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status ==
                EmailPasswordRecoveryCompletionStatus.PasswordReplaced);
        Assert.Equal(
            31,
            results.Count(result => result.Status ==
                EmailPasswordRecoveryCompletionStatus.AlreadyApplied));
    }

    [Fact]
    public async Task WrongProofAndStaleRevisionHaveSamePublicFailure()
    {
        var wrongSetup = await Setup();
        var staleSetup = await Setup();
        var context = Context();
        var wrong = await Coordinator(
            new Hasher(Hash(0x66)),
            wrongSetup.Repository).CompleteAsync(
                Enabled(),
                Request(wrongSetup, Reference()) with { Context = context },
                new Token(),
                CancellationToken.None);
        var stale = await Coordinator(
            new Hasher(Hash(0x55)),
            staleSetup.Repository).CompleteAsync(
                Enabled(),
                Request(staleSetup, Reference()) with
                {
                    Context = context,
                    ExpectedRevision = staleSetup.Aggregate.Revision + 1,
                },
                new Token(),
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Rejected,
            wrong.Status);
        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Rejected,
            stale.Status);
        Assert.Equal(wrong.PublicResult, stale.PublicResult);
        Assert.Equal(
            IdentityPublicErrorCode.AuthenticationFailed,
            wrong.PublicResult.ErrorCode);
    }

    [Fact]
    public async Task ExistingPasswordReferenceIsRejectedWithoutConsumingProof()
    {
        var setup = await Setup();

        var rejected = await Coordinator(
            new Hasher(Hash(0x55)),
            setup.Repository).CompleteAsync(
                Enabled(),
                Request(
                    setup,
                    setup.Aggregate.Credential.PasswordReference),
                new Token(),
                CancellationToken.None);
        var accepted = await Coordinator(
            new Hasher(Hash(0x55)),
            setup.Repository).CompleteAsync(
                Enabled(),
                Request(setup, Reference()),
                new Token(),
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Rejected,
            rejected.Status);
        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.PasswordReplaced,
            accepted.Status);
    }

    [Fact]
    public async Task DisabledPrerequisiteSkipsHasherAndRepository()
    {
        var setup = await Setup();
        var hasher = new Hasher(Hash(0x55));
        var repository = new CountingRepository(setup.Repository);

        var result = await Coordinator(hasher, repository).CompleteAsync(
            EmailAuthenticationPrerequisites.Disabled,
            Request(setup, Reference()),
            new Token(),
            CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Unavailable,
            result.Status);
        Assert.Equal(0, hasher.Calls);
        Assert.Equal(0, repository.RecoveryCalls);
    }

    [Fact]
    public async Task HashFailureDisposesTokenWithoutRepositoryCall()
    {
        var setup = await Setup();
        var repository = new CountingRepository(setup.Repository);
        var token = new Token();

        var result = await Coordinator(
            new Hasher(null),
            repository).CompleteAsync(
                Enabled(),
                Request(setup, Reference()),
                token,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Unavailable,
            result.Status);
        Assert.True(token.IsDisposed);
        Assert.Equal(0, repository.RecoveryCalls);
    }

    [Fact]
    public async Task PreCancellationDisposesTokenBeforeHashing()
    {
        var setup = await Setup();
        var hasher = new Hasher(Hash(0x55));
        var token = new Token();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                hasher,
                setup.Repository).CompleteAsync(
                    Enabled(),
                    Request(setup, Reference()),
                    token,
                    cancellation.Token));

        Assert.True(token.IsDisposed);
        Assert.Equal(0, hasher.Calls);
    }

    [Fact]
    public async Task OwnedReplacementCommitsLeaseAfterPasswordReplacement()
    {
        var setup = await Setup();
        var leaseFactory = new LeaseFactory(Reference());
        var token = new Token();
        var password = new PasswordSecret();

        var result = await OwnedCoordinator(
            leaseFactory,
            new Hasher(Hash(0x55)),
            setup.Repository).CompleteAsync(
                Enabled(),
                OwnedRequest(setup),
                token,
                password,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.PasswordReplaced,
            result.Status);
        Assert.True(Assert.Single(leaseFactory.Leases).Committed);
        Assert.True(token.IsDisposed);
        Assert.True(password.IsDisposed);
    }

    [Fact]
    public async Task RejectedProofRollsBackReplacementLease()
    {
        var setup = await Setup();
        var leaseFactory = new LeaseFactory(Reference());

        var result = await OwnedCoordinator(
            leaseFactory,
            new Hasher(Hash(0x66)),
            setup.Repository).CompleteAsync(
                Enabled(),
                OwnedRequest(setup),
                new Token(),
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Rejected,
            result.Status);
        Assert.True(Assert.Single(leaseFactory.Leases).RolledBack);
    }

    [Fact]
    public async Task DisabledOwnedRecoveryCreatesNoLeaseAndDisposesSecrets()
    {
        var setup = await Setup();
        var leaseFactory = new LeaseFactory(Reference());
        var token = new Token();
        var password = new PasswordSecret();

        var result = await OwnedCoordinator(
            leaseFactory,
            new Hasher(Hash(0x55)),
            setup.Repository).CompleteAsync(
                EmailAuthenticationPrerequisites.Disabled,
                OwnedRequest(setup),
                token,
                password,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryCompletionStatus.Unavailable,
            result.Status);
        Assert.Empty(leaseFactory.Leases);
        Assert.True(token.IsDisposed);
        Assert.True(password.IsDisposed);
    }

    [Fact]
    public async Task LeaseFactoryCancellationDisposesBothOwnedSecrets()
    {
        var setup = await Setup();
        var token = new Token();
        var password = new PasswordSecret();
        using var cancellation = new CancellationTokenSource();
        var leaseFactory = new LeaseFactory(Reference())
        {
            BeforeReturn = cancellation.Cancel,
        };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await OwnedCoordinator(
                leaseFactory,
                new Hasher(Hash(0x55)),
                setup.Repository).CompleteAsync(
                    Enabled(),
                    OwnedRequest(setup),
                    token,
                    password,
                    cancellation.Token));

        Assert.True(token.IsDisposed);
        Assert.True(password.IsDisposed);
    }

    private static EmailPasswordRecoveryCompletionCoordinator Coordinator(
        IEmailVerificationProofHasher hasher,
        IEmailCredentialRepository repository) =>
        new(hasher, repository);

    private static OwnedEmailPasswordRecoveryCompletionCoordinator OwnedCoordinator(
        IEmailPasswordCredentialLeaseFactory leaseFactory,
        IEmailVerificationProofHasher hasher,
        IEmailCredentialRepository repository) =>
        new(leaseFactory, Coordinator(hasher, repository));

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, true);

    private static IdentityApiRequestContext Context() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static CompleteEmailPasswordRecoveryRequest Request(
        SetupState setup,
        EmailPasswordCredentialReference replacement) =>
        new(
            1,
            Context(),
            setup.Aggregate.Credential.Id,
            setup.Proof.Token.Id,
            setup.Aggregate.Revision,
            Now.AddMinutes(1),
            replacement);

    private static CompleteOwnedEmailPasswordRecoveryRequest OwnedRequest(
        SetupState setup) =>
        new(
            1,
            Context(),
            setup.Aggregate.Credential.Id,
            setup.Proof.Token.Id,
            setup.Aggregate.Revision,
            Now.AddMinutes(1));

    private static async Task<SetupState> Setup()
    {
        var repository = new InMemoryEmailCredentialRepository();
        var registration = await repository.RegisterAsync(
            new RegisterEmailCredentialCommand(
                1,
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CanonicalEmailAddress(1, "user@example.com"),
                Reference(),
                Now.AddMinutes(-3)),
            CancellationToken.None);
        var registered = registration.Aggregate!;
        var verificationProof = Proof(
            registered,
            EmailAuthenticationProofPurpose.VerifyAddress,
            Hash(0x44),
            Now.AddMinutes(-2));
        await repository.TryAddProofAsync(
            verificationProof,
            CancellationToken.None);
        var verified = (await repository.VerifyAddressAsync(
            new ConsumeEmailProofCommand(
                1,
                registered.Credential.Id,
                verificationProof.Token.Id,
                registered.Revision,
                Hash(0x44),
                Now.AddMinutes(-1),
                null),
            CancellationToken.None)).Aggregate!;
        var recoveryProof = Proof(
            verified,
            EmailAuthenticationProofPurpose.RecoverPassword,
            Hash(0x55),
            Now);
        await repository.TryAddProofAsync(
            recoveryProof,
            CancellationToken.None);
        return new(repository, verified, recoveryProof);
    }

    private static EmailAuthenticationProofState Proof(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofPurpose purpose,
        string hash,
        DateTimeOffset createdAt) =>
        new(
            1,
            purpose,
            new EmailRecoveryTokenState(
                1,
                Guid.NewGuid(),
                aggregate.Credential.Id,
                hash,
                createdAt,
                createdAt.AddMinutes(30),
                null));

    private static EmailPasswordCredentialReference Reference() =>
        new(1, Guid.NewGuid());

    private static string Hash(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed record SetupState(
        InMemoryEmailCredentialRepository Repository,
        EmailCredentialAggregate Aggregate,
        EmailAuthenticationProofState Proof);

    private sealed class Hasher(string? digest) : IEmailVerificationProofHasher
    {
        public int Calls { get; private set; }

        public ValueTask<string?> HashAsync(
            IEmailVerificationToken token,
            CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(digest);
        }
    }

    private sealed class CountingRepository(
        IEmailCredentialRepository inner) : IEmailCredentialRepository
    {
        public int RecoveryCalls { get; private set; }

        public ValueTask<EmailCredentialAggregate?> FindByAddressAsync(
            CanonicalEmailAddress address,
            CancellationToken cancellationToken) =>
            inner.FindByAddressAsync(address, cancellationToken);

        public ValueTask<EmailCredentialTransitionResult> RegisterAsync(
            RegisterEmailCredentialCommand command,
            CancellationToken cancellationToken) =>
            inner.RegisterAsync(command, cancellationToken);

        public ValueTask<bool> TryAddProofAsync(
            EmailAuthenticationProofState proof,
            CancellationToken cancellationToken) =>
            inner.TryAddProofAsync(proof, cancellationToken);

        public ValueTask<EmailCredentialTransitionResult> VerifyAddressAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken) =>
            inner.VerifyAddressAsync(command, cancellationToken);

        public ValueTask<EmailCredentialTransitionResult> RecoverPasswordAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken)
        {
            RecoveryCalls++;
            return inner.RecoverPasswordAsync(command, cancellationToken);
        }
    }

    private sealed class LeaseFactory(
        EmailPasswordCredentialReference reference) :
        IEmailPasswordCredentialLeaseFactory
    {
        public Action? BeforeReturn { get; init; }
        public List<Lease> Leases { get; } = [];

        public ValueTask<IEmailPasswordCredentialLease?> CreateAsync(
            IEmailPasswordSecret password,
            CancellationToken cancellationToken)
        {
            BeforeReturn?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            var lease = new Lease(reference);
            Leases.Add(lease);
            return ValueTask.FromResult<IEmailPasswordCredentialLease?>(lease);
        }
    }

    private sealed class Lease(
        EmailPasswordCredentialReference reference) :
        IEmailPasswordCredentialLease
    {
        public EmailPasswordCredentialReference Reference { get; } = reference;
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }

        public void Commit() => Committed = true;

        public ValueTask DisposeAsync()
        {
            RolledBack = !Committed;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class PasswordSecret : IEmailPasswordSecret
    {
        private int disposed;

        public int Length => IsDisposed ? 0 : 16;
        public bool IsDisposed => Volatile.Read(ref disposed) != 0;

        public void CopyTo(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (destination.Length < Length)
            {
                throw new ArgumentException(
                    "Destination is too small.",
                    nameof(destination));
            }
        }

        public void Dispose() => Interlocked.Exchange(ref disposed, 1);
    }

    private sealed class Token : IEmailVerificationToken
    {
        private int disposed;

        public int Length => IsDisposed ? 0 : 32;
        public bool IsDisposed => Volatile.Read(ref disposed) != 0;

        public void CopyTo(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (destination.Length < Length)
            {
                throw new ArgumentException(
                    "Destination is too small.",
                    nameof(destination));
            }
        }

        public void Dispose() => Interlocked.Exchange(ref disposed, 1);
    }
}
