namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailVerificationProofPreparationTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PreparationStoresOnlyDigestAndDisposesRawToken()
    {
        var aggregate = UnverifiedCredential();
        var token = new VerificationToken();
        var store = new ReservationStore();
        var delivery = new Delivery();

        var result = await Coordinator(
            aggregate,
            new ProofSource(token),
            new ProofHasher(Hash(0x44)),
            store,
            delivery).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.Prepared, result.Status);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
        Assert.True(token.IsDisposed);
        Assert.True(store.Reservation!.Committed);
        Assert.False(store.Reservation.RolledBack);
        Assert.Equal(Hash(0x44), store.Proof!.Token.TokenHash);
        Assert.Equal(1, delivery.Calls);
        Assert.DoesNotContain(
            typeof(EmailRecoveryTokenState).GetProperties(),
            property => property.Name.Contains("Plaintext", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MissingAndVerifiedAddressesProduceSamePublicResultWithoutToken()
    {
        var aggregate = UnverifiedCredential();
        var context = Context();
        var source = new ProofSource(new VerificationToken());
        var missing = await Coordinator(
            (EmailCredentialAggregate?)null,
            source,
            new ProofHasher(Hash(0x44)),
            new ReservationStore(),
            new Delivery()).PrepareAsync(
                Enabled(),
                context,
                aggregate.Credential.Address,
                CancellationToken.None);
        var verified = aggregate with
        {
            Credential = aggregate.Credential with
            {
                AddressVerifiedAt = Now,
                UpdatedAt = Now,
            },
            Revision = 2,
        };
        var alreadyVerified = await Coordinator(
            verified,
            source,
            new ProofHasher(Hash(0x44)),
            new ReservationStore(),
            new Delivery()).PrepareAsync(
                Enabled(),
                context,
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.NoAction, missing.Status);
        Assert.Equal(
            EmailVerificationPreparationStatus.NoAction,
            alreadyVerified.Status);
        Assert.Equal(missing.PublicResult, alreadyVerified.PublicResult);
        Assert.Equal(0, source.CreateCalls);
    }

    [Fact]
    public async Task DisabledPrerequisiteMakesNoLookup()
    {
        var aggregate = UnverifiedCredential();
        var repository = new CredentialRepository(aggregate);

        var result = await Coordinator(
            repository,
            new ProofSource(new VerificationToken()),
            new ProofHasher(Hash(0x44)),
            new ReservationStore(),
            new Delivery()).PrepareAsync(
                EmailAuthenticationPrerequisites.Disabled,
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.Unavailable, result.Status);
        Assert.Equal(0, repository.FindCalls);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
    }

    [Fact]
    public async Task HashFailureDisposesTokenWithoutReservation()
    {
        var aggregate = UnverifiedCredential();
        var token = new VerificationToken();
        var store = new ReservationStore();

        var result = await Coordinator(
            aggregate,
            new ProofSource(token),
            new ProofHasher(null),
            store,
            new Delivery()).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.Unavailable, result.Status);
        Assert.True(token.IsDisposed);
        Assert.Equal(0, store.Calls);
    }

    [Fact]
    public async Task ExistingActiveProofSkipsDeliveryAndDisposesToken()
    {
        var aggregate = UnverifiedCredential();
        var token = new VerificationToken();
        var store = new ReservationStore { RejectReservation = true };
        var delivery = new Delivery();

        var result = await Coordinator(
            aggregate,
            new ProofSource(token),
            new ProofHasher(Hash(0x44)),
            store,
            delivery).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.NoAction, result.Status);
        Assert.True(token.IsDisposed);
        Assert.Equal(0, delivery.Calls);
    }

    [Fact]
    public async Task DeliveryFailureRollsBackReservationAndDisposesToken()
    {
        var aggregate = UnverifiedCredential();
        var token = new VerificationToken();
        var store = new ReservationStore();

        var result = await Coordinator(
            aggregate,
            new ProofSource(token),
            new ProofHasher(Hash(0x44)),
            store,
            new Delivery { Status = EmailVerificationDeliveryStatus.Unavailable })
            .PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.Unavailable, result.Status);
        Assert.True(store.Reservation!.RolledBack);
        Assert.False(store.Reservation.Committed);
        Assert.True(token.IsDisposed);
    }

    [Fact]
    public async Task CommitFailureRollsBackReservation()
    {
        var aggregate = UnverifiedCredential();
        var store = new ReservationStore { CommitResult = false };

        var result = await Coordinator(
            aggregate,
            new ProofSource(new VerificationToken()),
            new ProofHasher(Hash(0x44)),
            store,
            new Delivery()).PrepareAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                CancellationToken.None);

        Assert.Equal(EmailVerificationPreparationStatus.Unavailable, result.Status);
        Assert.True(store.Reservation!.RolledBack);
    }

    [Fact]
    public async Task DeliveryCancellationRollsBackAndDisposesToken()
    {
        var aggregate = UnverifiedCredential();
        var token = new VerificationToken();
        var store = new ReservationStore();
        using var cancellation = new CancellationTokenSource();
        var delivery = new Delivery { BeforeReturn = cancellation.Cancel };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                aggregate,
                new ProofSource(token),
                new ProofHasher(Hash(0x44)),
                store,
                delivery).PrepareAsync(
                    Enabled(),
                    Context(),
                    aggregate.Credential.Address,
                    cancellation.Token));

        Assert.True(store.Reservation!.RolledBack);
        Assert.True(token.IsDisposed);
    }

    [Fact]
    public async Task PreCancellationCreatesNoToken()
    {
        var aggregate = UnverifiedCredential();
        var source = new ProofSource(new VerificationToken());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                aggregate,
                source,
                new ProofHasher(Hash(0x44)),
                new ReservationStore(),
                new Delivery()).PrepareAsync(
                    Enabled(),
                    Context(),
                    aggregate.Credential.Address,
                    cancellation.Token));

        Assert.Equal(0, source.CreateCalls);
    }

    private static EmailVerificationProofPreparationCoordinator Coordinator(
        EmailCredentialAggregate? aggregate,
        IEmailVerificationProofSource source,
        IEmailVerificationProofHasher hasher,
        IEmailVerificationProofReservationStore store,
        IEmailVerificationDelivery delivery) =>
        Coordinator(
            new CredentialRepository(aggregate),
            source,
            hasher,
            store,
            delivery);

    private static EmailVerificationProofPreparationCoordinator Coordinator(
        IEmailCredentialRepository repository,
        IEmailVerificationProofSource source,
        IEmailVerificationProofHasher hasher,
        IEmailVerificationProofReservationStore store,
        IEmailVerificationDelivery delivery) =>
        new(repository, source, hasher, store, delivery);

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, true);

    private static IdentityApiRequestContext Context() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static EmailCredentialAggregate UnverifiedCredential() =>
        new(
            new EmailCredentialState(
                1,
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CanonicalEmailAddress(1, "user@example.com"),
                null,
                new EmailPasswordCredentialReference(1, Guid.NewGuid()),
                Now.AddMinutes(-1),
                Now.AddMinutes(-1)),
            1);

    private static string Hash(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class CredentialRepository(
        EmailCredentialAggregate? aggregate) : IEmailCredentialRepository
    {
        public int FindCalls { get; private set; }

        public ValueTask<EmailCredentialAggregate?> FindByAddressAsync(
            CanonicalEmailAddress address,
            CancellationToken cancellationToken)
        {
            FindCalls++;
            return ValueTask.FromResult(aggregate);
        }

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

    private sealed class ProofSource(VerificationToken token) :
        IEmailVerificationProofSource
    {
        public int CreateCalls { get; private set; }

        public EmailVerificationProofMaterial Create()
        {
            CreateCalls++;
            return new(Guid.NewGuid(), token);
        }
    }

    private sealed class ProofHasher(string? digest) :
        IEmailVerificationProofHasher
    {
        public ValueTask<string?> HashAsync(
            IEmailVerificationToken token,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(digest);
    }

    private sealed class ReservationStore :
        IEmailVerificationProofReservationStore
    {
        public bool RejectReservation { get; init; }
        public bool CommitResult { get; init; } = true;
        public int Calls { get; private set; }
        public EmailAuthenticationProofState? Proof { get; private set; }
        public Reservation? Reservation { get; private set; }

        public ValueTask<IEmailVerificationProofReservation?> TryReserveAsync(
            EmailAuthenticationProofState proof,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (RejectReservation)
            {
                return ValueTask.FromResult<IEmailVerificationProofReservation?>(null);
            }

            Proof = proof;
            Reservation = new Reservation(CommitResult);
            return ValueTask.FromResult<IEmailVerificationProofReservation?>(
                Reservation);
        }
    }

    private sealed class Reservation(bool commitResult) :
        IEmailVerificationProofReservation
    {
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }

        public ValueTask<bool> CommitAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Committed = commitResult;
            return ValueTask.FromResult(commitResult);
        }

        public ValueTask DisposeAsync()
        {
            RolledBack = !Committed;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Delivery : IEmailVerificationDelivery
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
