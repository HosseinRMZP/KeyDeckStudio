namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailVerificationCompletionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactPresentedTokenVerifiesAndIsDisposed()
    {
        var setup = await Setup();
        var token = new VerificationToken();

        var result = await Coordinator(
            new Hasher(Hash(0x44)),
            setup.Repository).CompleteAsync(
                Enabled(),
                Request(setup.Aggregate, setup.Proof),
                token,
                CancellationToken.None);

        Assert.Equal(EmailVerificationCompletionStatus.Verified, result.Status);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
        Assert.True(token.IsDisposed);
    }

    [Fact]
    public async Task ConcurrentConsumptionHasOneMutationAndExactReplays()
    {
        var setup = await Setup();
        var request = Request(setup.Aggregate, setup.Proof);
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => Coordinator(
                new Hasher(Hash(0x44)),
                setup.Repository).CompleteAsync(
                    Enabled(),
                    request,
                    new VerificationToken(),
                    CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status == EmailVerificationCompletionStatus.Verified);
        Assert.Equal(
            31,
            results.Count(result =>
                result.Status == EmailVerificationCompletionStatus.AlreadyApplied));
        Assert.All(
            results,
            result => Assert.Equal(
                IdentityPublicOutcome.Accepted,
                result.PublicResult.Outcome));
    }

    [Fact]
    public async Task WrongTokenAndStaleRevisionHaveSamePublicFailure()
    {
        var wrongSetup = await Setup();
        var staleSetup = await Setup();
        var context = Context();
        var wrong = await Coordinator(
            new Hasher(Hash(0x55)),
            wrongSetup.Repository).CompleteAsync(
                Enabled(),
                Request(wrongSetup.Aggregate, wrongSetup.Proof) with
                {
                    Context = context,
                },
                new VerificationToken(),
                CancellationToken.None);
        var stale = await Coordinator(
            new Hasher(Hash(0x44)),
            staleSetup.Repository).CompleteAsync(
                Enabled(),
                Request(staleSetup.Aggregate, staleSetup.Proof) with
                {
                    Context = context,
                    ExpectedRevision = staleSetup.Aggregate.Revision + 1,
                },
                new VerificationToken(),
                CancellationToken.None);

        Assert.Equal(EmailVerificationCompletionStatus.Rejected, wrong.Status);
        Assert.Equal(EmailVerificationCompletionStatus.Rejected, stale.Status);
        Assert.Equal(wrong.PublicResult, stale.PublicResult);
        Assert.Equal(
            IdentityPublicErrorCode.AuthenticationFailed,
            wrong.PublicResult.ErrorCode);
    }

    [Fact]
    public async Task DisabledPrerequisiteSkipsHasherAndRepository()
    {
        var setup = await Setup();
        var hasher = new Hasher(Hash(0x44));
        var repository = new CountingRepository(setup.Repository);

        var result = await Coordinator(hasher, repository).CompleteAsync(
            EmailAuthenticationPrerequisites.Disabled,
            Request(setup.Aggregate, setup.Proof),
            new VerificationToken(),
            CancellationToken.None);

        Assert.Equal(EmailVerificationCompletionStatus.Unavailable, result.Status);
        Assert.Equal(0, hasher.Calls);
        Assert.Equal(0, repository.VerifyCalls);
    }

    [Fact]
    public async Task HashFailureDisposesTokenWithoutRepositoryCall()
    {
        var setup = await Setup();
        var repository = new CountingRepository(setup.Repository);
        var token = new VerificationToken();

        var result = await Coordinator(
            new Hasher(null),
            repository).CompleteAsync(
                Enabled(),
                Request(setup.Aggregate, setup.Proof),
                token,
                CancellationToken.None);

        Assert.Equal(EmailVerificationCompletionStatus.Unavailable, result.Status);
        Assert.True(token.IsDisposed);
        Assert.Equal(0, repository.VerifyCalls);
    }

    [Fact]
    public async Task PreCancellationDisposesTokenBeforeHashing()
    {
        var setup = await Setup();
        var hasher = new Hasher(Hash(0x44));
        var token = new VerificationToken();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                hasher,
                setup.Repository).CompleteAsync(
                    Enabled(),
                    Request(setup.Aggregate, setup.Proof),
                    token,
                    cancellation.Token));

        Assert.True(token.IsDisposed);
        Assert.Equal(0, hasher.Calls);
    }

    [Fact]
    public async Task HashCancellationPropagatesAndDisposesToken()
    {
        var setup = await Setup();
        var token = new VerificationToken();
        using var cancellation = new CancellationTokenSource();
        var hasher = new Hasher(Hash(0x44))
        {
            BeforeReturn = cancellation.Cancel,
        };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                hasher,
                setup.Repository).CompleteAsync(
                    Enabled(),
                    Request(setup.Aggregate, setup.Proof),
                    token,
                    cancellation.Token));

        Assert.True(token.IsDisposed);
    }

    [Fact]
    public async Task InvalidRequestStillDisposesOwnedToken()
    {
        var setup = await Setup();
        var token = new VerificationToken();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await Coordinator(
                new Hasher(Hash(0x44)),
                setup.Repository).CompleteAsync(
                    Enabled(),
                    Request(setup.Aggregate, setup.Proof) with
                    {
                        ProofId = Guid.Empty,
                    },
                    token,
                    CancellationToken.None));

        Assert.True(token.IsDisposed);
    }

    private static EmailVerificationCompletionCoordinator Coordinator(
        IEmailVerificationProofHasher hasher,
        IEmailCredentialRepository repository) =>
        new(hasher, repository);

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, true);

    private static IdentityApiRequestContext Context() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static CompleteEmailVerificationRequest Request(
        EmailCredentialAggregate aggregate,
        EmailAuthenticationProofState proof) =>
        new(
            1,
            Context(),
            aggregate.Credential.Id,
            proof.Token.Id,
            aggregate.Revision,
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
                new EmailPasswordCredentialReference(1, Guid.NewGuid()),
                Now),
            CancellationToken.None);
        var aggregate = registration.Aggregate!;
        var proof = new EmailAuthenticationProofState(
            1,
            EmailAuthenticationProofPurpose.VerifyAddress,
            new EmailRecoveryTokenState(
                1,
                Guid.NewGuid(),
                aggregate.Credential.Id,
                Hash(0x44),
                Now,
                Now.AddMinutes(30),
                null));
        Assert.True(await repository.TryAddProofAsync(
            proof,
            CancellationToken.None));
        return new(repository, aggregate, proof);
    }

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
        public Action? BeforeReturn { get; init; }

        public ValueTask<string?> HashAsync(
            IEmailVerificationToken token,
            CancellationToken cancellationToken)
        {
            Calls++;
            BeforeReturn?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(digest);
        }
    }

    private sealed class CountingRepository(
        IEmailCredentialRepository inner) : IEmailCredentialRepository
    {
        public int VerifyCalls { get; private set; }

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
            CancellationToken cancellationToken)
        {
            VerifyCalls++;
            return inner.VerifyAddressAsync(command, cancellationToken);
        }

        public ValueTask<EmailCredentialTransitionResult> RecoverPasswordAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken) =>
            inner.RecoverPasswordAsync(command, cancellationToken);
    }

    private sealed class VerificationToken : IEmailVerificationToken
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
