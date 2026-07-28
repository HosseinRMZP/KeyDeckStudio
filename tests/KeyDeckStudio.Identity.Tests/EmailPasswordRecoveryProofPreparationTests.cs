namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailPasswordRecoveryProofPreparationTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task VerifiedAddressPreparesPurposeBoundRecoveryProof()
    {
        var aggregate = Credential(verified: true);
        var token = new Token();
        var store = new Store();

        var result = await Coordinator(
            aggregate,
            new Source(token),
            new Hasher(Hash(0x44)),
            store,
            new Delivery()).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.Prepared,
            result.Status);
        Assert.Equal(
            EmailAuthenticationProofPurpose.RecoverPassword,
            store.Proof!.Purpose);
        Assert.Equal(Hash(0x44), store.Proof.Token.TokenHash);
        Assert.True(store.Reservation!.Committed);
        Assert.True(token.IsDisposed);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
    }

    [Fact]
    public async Task MissingAndUnverifiedAddressesAreIdenticalAcceptedNoOps()
    {
        var unverified = Credential(verified: false);
        var context = Context();
        var source = new Source(new Token());
        var missing = await Coordinator(
            null,
            source,
            new Hasher(Hash(0x44)),
            new Store(),
            new Delivery()).PrepareAsync(
                Enabled(),
                context,
                unverified.Credential.Address,
                CancellationToken.None);
        var notVerified = await Coordinator(
            unverified,
            source,
            new Hasher(Hash(0x44)),
            new Store(),
            new Delivery()).PrepareAsync(
                Enabled(),
                context,
                unverified.Credential.Address,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.NoAction,
            missing.Status);
        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.NoAction,
            notVerified.Status);
        Assert.Equal(missing.PublicResult, notVerified.PublicResult);
        Assert.Equal(IdentityPublicOutcome.Accepted, missing.PublicResult.Outcome);
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task ExistingRecoveryProofSkipsDeliveryAndDisposesToken()
    {
        var aggregate = Credential(verified: true);
        var token = new Token();
        var delivery = new Delivery();

        var result = await Coordinator(
            aggregate,
            new Source(token),
            new Hasher(Hash(0x44)),
            new Store { Reject = true },
            delivery).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.NoAction,
            result.Status);
        Assert.Equal(0, delivery.Calls);
        Assert.True(token.IsDisposed);
    }

    [Fact]
    public async Task DeliveryFailureRollsBackAndDisposesToken()
    {
        var aggregate = Credential(verified: true);
        var token = new Token();
        var store = new Store();

        var result = await Coordinator(
            aggregate,
            new Source(token),
            new Hasher(Hash(0x44)),
            store,
            new Delivery { Status = EmailVerificationDeliveryStatus.Unavailable })
            .PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.Unavailable,
            result.Status);
        Assert.True(store.Reservation!.RolledBack);
        Assert.True(token.IsDisposed);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
    }

    [Fact]
    public async Task HashFailureCreatesNoReservationAndDisposesToken()
    {
        var aggregate = Credential(verified: true);
        var token = new Token();
        var store = new Store();

        var result = await Coordinator(
            aggregate,
            new Source(token),
            new Hasher(null),
            store,
            new Delivery()).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.Unavailable,
            result.Status);
        Assert.Equal(0, store.Calls);
        Assert.True(token.IsDisposed);
    }

    [Fact]
    public async Task DisabledPrerequisiteCreatesNoToken()
    {
        var aggregate = Credential(verified: true);
        var source = new Source(new Token());

        var result = await Coordinator(
            aggregate,
            source,
            new Hasher(Hash(0x44)),
            new Store(),
            new Delivery()).PrepareAsync(
                EmailAuthenticationPrerequisites.Disabled,
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(
            EmailPasswordRecoveryPreparationStatus.Unavailable,
            result.Status);
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task DeliveryCancellationRollsBackAndDisposesToken()
    {
        var aggregate = Credential(verified: true);
        var token = new Token();
        var store = new Store();
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                aggregate,
                new Source(token),
                new Hasher(Hash(0x44)),
                store,
                new Delivery { BeforeReturn = cancellation.Cancel }).PrepareAsync(
                    Enabled(),
                    Context(),
                    aggregate.Credential.Address,
                    cancellation.Token));

        Assert.True(store.Reservation!.RolledBack);
        Assert.True(token.IsDisposed);
    }

    private static EmailPasswordRecoveryProofPreparationCoordinator Coordinator(
        EmailCredentialAggregate? aggregate,
        IEmailVerificationProofSource source,
        IEmailVerificationProofHasher hasher,
        IEmailVerificationProofReservationStore store,
        IEmailPasswordRecoveryDelivery delivery) =>
        new(new Repository(aggregate), source, hasher, store, delivery);

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, true);

    private static IdentityApiRequestContext Context() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static EmailCredentialAggregate Credential(bool verified) =>
        new(
            new EmailCredentialState(
                1,
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CanonicalEmailAddress(1, "user@example.com"),
                verified ? Now.AddMinutes(-1) : null,
                new EmailPasswordCredentialReference(1, Guid.NewGuid()),
                Now.AddMinutes(-2),
                Now.AddMinutes(-1)),
            verified ? 2 : 1);

    private static string Hash(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class Repository(EmailCredentialAggregate? aggregate) :
        IEmailCredentialRepository
    {
        public ValueTask<EmailCredentialAggregate?> FindByAddressAsync(
            CanonicalEmailAddress address,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(aggregate);

        public ValueTask<EmailCredentialTransitionResult> RegisterAsync(
            RegisterEmailCredentialCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<bool> TryAddProofAsync(
            EmailAuthenticationProofState proof,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<EmailCredentialTransitionResult> VerifyAddressAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<EmailCredentialTransitionResult> RecoverPasswordAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class Source(Token token) : IEmailVerificationProofSource
    {
        public int Calls { get; private set; }

        public EmailVerificationProofMaterial Create()
        {
            Calls++;
            return new(Guid.NewGuid(), token);
        }
    }

    private sealed class Hasher(string? digest) : IEmailVerificationProofHasher
    {
        public ValueTask<string?> HashAsync(
            IEmailVerificationToken token,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(digest);
    }

    private sealed class Store : IEmailVerificationProofReservationStore
    {
        public bool Reject { get; init; }
        public int Calls { get; private set; }
        public EmailAuthenticationProofState? Proof { get; private set; }
        public Reservation? Reservation { get; private set; }

        public ValueTask<IEmailVerificationProofReservation?> TryReserveAsync(
            EmailAuthenticationProofState proof,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (Reject)
            {
                return ValueTask.FromResult<IEmailVerificationProofReservation?>(null);
            }

            Proof = proof;
            Reservation = new Reservation();
            return ValueTask.FromResult<IEmailVerificationProofReservation?>(
                Reservation);
        }
    }

    private sealed class Reservation : IEmailVerificationProofReservation
    {
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }

        public ValueTask<bool> CommitAsync(CancellationToken cancellationToken)
        {
            Committed = true;
            return ValueTask.FromResult(true);
        }

        public ValueTask DisposeAsync()
        {
            RolledBack = !Committed;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Delivery : IEmailPasswordRecoveryDelivery
    {
        public EmailVerificationDeliveryStatus Status { get; init; } =
            EmailVerificationDeliveryStatus.Accepted;
        public Action? BeforeReturn { get; init; }
        public int Calls { get; private set; }

        public ValueTask<EmailVerificationDeliveryStatus> DeliverAsync(
            CanonicalEmailAddress address,
            IEmailVerificationToken token,
            CancellationToken cancellationToken)
        {
            Calls++;
            BeforeReturn?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Status);
        }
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
