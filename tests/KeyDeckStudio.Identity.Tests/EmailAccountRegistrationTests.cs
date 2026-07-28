namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailAccountRegistrationTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RegistrationCommitsAccountAndCredentialTogether()
    {
        var writer = new AtomicWriter();
        var leaseFactory = new LeaseFactory(Reference());
        var password = new PasswordSecret();
        var request = Request();

        var result = await Coordinator(leaseFactory, writer).RegisterAsync(
            Enabled(),
            request,
            password,
            CancellationToken.None);

        Assert.Equal(EmailAccountRegistrationWriteStatus.Registered, result.Status);
        Assert.Equal(request.ProposedAccountId, result.UserAccountId);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
        Assert.Equal(1, writer.AccountCount);
        Assert.Equal(1, writer.CredentialCount);
        Assert.True(password.IsDisposed);
        Assert.True(Assert.Single(leaseFactory.Leases).Committed);
    }

    [Fact]
    public async Task ExactReplayIsIdempotent()
    {
        var writer = new AtomicWriter();
        var reference = Reference();
        var request = Request();
        var leaseFactory = new LeaseFactory(reference);

        var first = await Coordinator(
            leaseFactory,
            writer).RegisterAsync(
                Enabled(),
                request,
                new PasswordSecret(),
                CancellationToken.None);
        var replay = await Coordinator(
            leaseFactory,
            writer).RegisterAsync(
                Enabled(),
                request,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailAccountRegistrationWriteStatus.Registered, first.Status);
        Assert.Equal(
            EmailAccountRegistrationWriteStatus.AlreadyApplied,
            replay.Status);
        Assert.Equal(1, writer.AccountCount);
        Assert.Equal(1, writer.CredentialCount);
        Assert.All(leaseFactory.Leases, lease => Assert.True(lease.Committed));
    }

    [Fact]
    public async Task ConcurrentAddressRaceHasOneAccountAndGenericPublicResults()
    {
        var writer = new AtomicWriter();
        var factories = Enumerable.Range(0, 32)
            .Select(_ => new LeaseFactory(Reference()))
            .ToArray();
        var tasks = factories
            .Select(factory => Coordinator(
                factory,
                writer).RegisterAsync(
                    Enabled(),
                    Request(),
                    new PasswordSecret(),
                    CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status ==
                EmailAccountRegistrationWriteStatus.Registered);
        Assert.Equal(
            31,
            results.Count(result => result.Status ==
                EmailAccountRegistrationWriteStatus.AddressUnavailable));
        Assert.All(
            results,
            result => Assert.Equal(
                IdentityPublicOutcome.Accepted,
                result.PublicResult.Outcome));
        Assert.Equal(1, writer.AccountCount);
        Assert.Equal(1, writer.CredentialCount);
        Assert.Equal(
            1,
            factories.SelectMany(factory => factory.Leases)
                .Count(lease => lease.Committed));
        Assert.Equal(
            31,
            factories.SelectMany(factory => factory.Leases)
                .Count(lease => lease.RolledBack));
    }

    [Fact]
    public async Task DisabledPrerequisiteSkipsHasherAndWriter()
    {
        var writer = new AtomicWriter();
        var hasher = new LeaseFactory(Reference());

        var result = await Coordinator(hasher, writer).RegisterAsync(
            EmailAuthenticationPrerequisites.Disabled,
            Request(),
            new PasswordSecret(),
            CancellationToken.None);

        Assert.Equal(EmailAccountRegistrationWriteStatus.Unavailable, result.Status);
        Assert.Equal(0, hasher.CreateCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task HasherFailureSkipsWriterAndDisposesPassword()
    {
        var writer = new AtomicWriter();
        var password = new PasswordSecret();

        var result = await Coordinator(
            new LeaseFactory(null),
            writer).RegisterAsync(
                Enabled(),
                Request(),
                password,
                CancellationToken.None);

        Assert.Equal(EmailAccountRegistrationWriteStatus.Unavailable, result.Status);
        Assert.Equal(0, writer.WriteCalls);
        Assert.True(password.IsDisposed);
        Assert.Equal(
            IdentityPublicErrorCode.TemporarilyUnavailable,
            result.PublicResult.ErrorCode);
    }

    [Fact]
    public async Task WriterFailureLeavesNoPartialAccountOrCredential()
    {
        var writer = new AtomicWriter { FailBeforeCommit = true };
        var leaseFactory = new LeaseFactory(Reference());

        var result = await Coordinator(
            leaseFactory,
            writer).RegisterAsync(
                Enabled(),
                Request(),
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailAccountRegistrationWriteStatus.Unavailable, result.Status);
        Assert.Equal(0, writer.AccountCount);
        Assert.Equal(0, writer.CredentialCount);
        Assert.True(Assert.Single(leaseFactory.Leases).RolledBack);
    }

    [Fact]
    public async Task PreCancellationDisposesPasswordWithoutCallingDependencies()
    {
        var writer = new AtomicWriter();
        var hasher = new LeaseFactory(Reference());
        var password = new PasswordSecret();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(hasher, writer).RegisterAsync(
                Enabled(),
                Request(),
                password,
                cancellation.Token));

        Assert.True(password.IsDisposed);
        Assert.Equal(0, hasher.CreateCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task HasherCancellationPropagatesAndDisposesPassword()
    {
        var writer = new AtomicWriter();
        var password = new PasswordSecret();
        using var cancellation = new CancellationTokenSource();
        var hasher = new LeaseFactory(Reference())
        {
            BeforeReturn = cancellation.Cancel,
        };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(hasher, writer).RegisterAsync(
                Enabled(),
                Request(),
                password,
                cancellation.Token));

        Assert.True(password.IsDisposed);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public void WriterRejectsNonAtomicAccountAndCredentialOwnership()
    {
        var request = Request();
        var account = new UserAccount(
            1,
            request.ProposedAccountId,
            UserAccountStatus.Active,
            Now,
            Now);
        var command = new EmailAccountRegistrationCommand(
            1,
            account,
            new RegisterEmailCredentialCommand(
                1,
                request.ProposedCredentialId,
                Guid.NewGuid(),
                request.Address,
                Reference(),
                Now));

        Assert.Throws<ArgumentException>(
            () => EmailAccountRegistrationPolicy.Validate(command));
    }

    private static EmailAccountRegistrationCoordinator Coordinator(
        IEmailPasswordCredentialLeaseFactory hasher,
        IEmailAccountRegistrationWriter writer) =>
        new(hasher, writer);

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, true);

    private static EmailAccountRegistrationRequest Request() =>
        new(
            1,
            new IdentityApiRequestContext(
                1,
                Guid.NewGuid(),
                Now,
                Now.AddMinutes(1),
                Guid.NewGuid()),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CanonicalEmailAddress(1, "user@example.com"),
            Now);

    private static EmailPasswordCredentialReference Reference() =>
        new(1, Guid.NewGuid());

    private sealed class AtomicWriter : IEmailAccountRegistrationWriter
    {
        private readonly object sync = new();
        private readonly Dictionary<Guid, UserAccount> accounts = [];
        private readonly Dictionary<string, EmailAccountRegistrationCommand> credentials =
            new(StringComparer.Ordinal);

        public bool FailBeforeCommit { get; init; }
        public int WriteCalls { get; private set; }
        public int AccountCount
        {
            get
            {
                lock (sync)
                {
                    return accounts.Count;
                }
            }
        }

        public int CredentialCount
        {
            get
            {
                lock (sync)
                {
                    return credentials.Count;
                }
            }
        }

        public ValueTask<EmailAccountRegistrationWriteStatus> RegisterAsync(
            EmailAccountRegistrationCommand command,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EmailAccountRegistrationPolicy.Validate(command);
            lock (sync)
            {
                WriteCalls++;
                if (FailBeforeCommit)
                {
                    throw new InvalidOperationException("injected failure");
                }

                var address = command.Credential.Address.Value;
                if (credentials.TryGetValue(address, out var existing))
                {
                    return ValueTask.FromResult(
                        existing == command
                            ? EmailAccountRegistrationWriteStatus.AlreadyApplied
                            : EmailAccountRegistrationWriteStatus.AddressUnavailable);
                }

                accounts.Add(command.ProposedAccount.Id, command.ProposedAccount);
                credentials.Add(address, command);
                return ValueTask.FromResult(
                    EmailAccountRegistrationWriteStatus.Registered);
            }
        }
    }

    private sealed class LeaseFactory(
        EmailPasswordCredentialReference? reference) :
        IEmailPasswordCredentialLeaseFactory
    {
        private readonly object sync = new();
        public int CreateCalls { get; private set; }
        public Action? BeforeReturn { get; init; }
        public List<Lease> Leases { get; } = [];

        public ValueTask<IEmailPasswordCredentialLease?> CreateAsync(
            IEmailPasswordSecret password,
            CancellationToken cancellationToken)
        {
            CreateCalls++;
            BeforeReturn?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            if (reference is null)
            {
                return ValueTask.FromResult<IEmailPasswordCredentialLease?>(null);
            }

            var lease = new Lease(reference);
            lock (sync)
            {
                Leases.Add(lease);
            }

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
}
