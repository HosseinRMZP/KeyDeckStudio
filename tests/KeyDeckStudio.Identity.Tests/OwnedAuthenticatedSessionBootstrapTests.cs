using System.Security.Cryptography;

namespace KeyDeckStudio.Identity.Tests;

public sealed class OwnedAuthenticatedSessionBootstrapTests
{
    private const string Hash =
        "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private static readonly byte[] CredentialBytes =
        Enumerable.Range(1, 48).Select(value => (byte)value).ToArray();
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SuccessfulWriteTransfersCommittedCredentialOwnership()
    {
        var account = Account();
        var lease = new Lease(Material(), CredentialBytes);
        var writer = new Writer(account);

        await using var result = await Coordinator(
            new LeaseFactory(lease),
            writer).CreateAsync(Request(account), CancellationToken.None);

        var copied = new byte[result.CredentialLength];
        result.CopyRefreshCredentialTo(copied);
        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, result.Status);
        Assert.Equal(CredentialBytes, copied);
        Assert.True(lease.Committed);
        Assert.False(lease.IsDisposed);
        Assert.Equal(1, writer.SessionCount);
        Assert.Equal(1, writer.RefreshRecordCount);
    }

    [Fact]
    public async Task SuccessfulResultDisposalClearsCredential()
    {
        var account = Account();
        var lease = new Lease(Material(), CredentialBytes);
        var result = await Coordinator(
            new LeaseFactory(lease),
            new Writer(account)).CreateAsync(Request(account), CancellationToken.None);

        await result.DisposeAsync();
        await result.DisposeAsync();

        Assert.True(lease.IsDisposed);
        Assert.True(lease.Secret.IsCleared);
        Assert.Equal(0, result.CredentialLength);
        Assert.Throws<ObjectDisposedException>(
            () => result.CopyRefreshCredentialTo(new byte[CredentialBytes.Length]));
    }

    [Fact]
    public async Task WriterFailureRollsBackAndClearsCredential()
    {
        var account = Account();
        var lease = new Lease(Material(), CredentialBytes);
        var writer = new Writer(account) { FailBeforeCommit = true };

        await using var result = await Coordinator(
            new LeaseFactory(lease),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.True(lease.RolledBack);
        Assert.True(lease.Secret.IsCleared);
        Assert.Equal(0, writer.SessionCount);
        Assert.Equal(0, writer.RefreshRecordCount);
    }

    [Fact]
    public async Task ChangedAccountRollsBackCredentialAndWritesNothing()
    {
        var account = Account();
        var lease = new Lease(Material(), CredentialBytes);

        await using var result = await Coordinator(
            new LeaseFactory(lease),
            new Writer(account with { UpdatedAt = Now })).CreateAsync(
                Request(account),
                CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable,
            result.Status);
        Assert.True(lease.RolledBack);
        Assert.True(lease.Secret.IsCleared);
    }

    [Fact]
    public async Task InvalidCredentialLengthSkipsWriterAndClearsCredential()
    {
        var account = Account();
        var lease = new Lease(Material(), new byte[8]);
        var writer = new Writer(account);

        await using var result = await Coordinator(
            new LeaseFactory(lease),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.Equal(0, writer.WriteCalls);
        Assert.True(lease.Secret.IsCleared);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public async Task InactiveAccountSkipsLeaseCreation(UserAccountStatus status)
    {
        var account = Account() with { Status = status };
        var factory = new LeaseFactory(new Lease(Material(), CredentialBytes));
        var writer = new Writer(account);

        await using var result = await Coordinator(factory, writer).CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable,
            result.Status);
        Assert.Equal(0, factory.CreateCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task PreCancellationSkipsLeaseAndWriter()
    {
        var account = Account();
        var factory = new LeaseFactory(new Lease(Material(), CredentialBytes));
        var writer = new Writer(account);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(factory, writer).CreateAsync(
                Request(account),
                cancellation.Token));

        Assert.Equal(0, factory.CreateCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task ExactReplayReturnsOwnedCredentialWithoutSecondMutation()
    {
        var account = Account();
        var material = Material();
        var writer = new Writer(account);
        var firstLease = new Lease(material, CredentialBytes);
        var replayLease = new Lease(material, CredentialBytes);

        await using var first = await Coordinator(
            new LeaseFactory(firstLease),
            writer).CreateAsync(Request(account), CancellationToken.None);
        await using var replay = await Coordinator(
            new LeaseFactory(replayLease),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, first.Status);
        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied,
            replay.Status);
        Assert.True(firstLease.Committed);
        Assert.True(replayLease.Committed);
        Assert.Equal(1, writer.SessionCount);
        Assert.Equal(1, writer.RefreshRecordCount);
    }

    [Fact]
    public async Task DiagnosticsNeverContainCredentialHashOrOpaqueIds()
    {
        var account = Account();
        var material = Material();
        var lease = new Lease(material, CredentialBytes);
        await using var result = await Coordinator(
            new LeaseFactory(lease),
            new Writer(account)).CreateAsync(Request(account), CancellationToken.None);

        var text = result.ToString();

        Assert.DoesNotContain(Hash, text, StringComparison.Ordinal);
        Assert.DoesNotContain(
            material.SessionId.ToString(),
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            Convert.ToHexString(CredentialBytes),
            text,
            StringComparison.Ordinal);
    }

    private static OwnedAuthenticatedSessionBootstrapCoordinator Coordinator(
        IAuthenticatedSessionBootstrapLeaseFactory factory,
        IAuthenticatedSessionBootstrapWriter writer) =>
        new(factory, writer);

    private static AuthenticatedSessionBootstrapRequest Request(UserAccount account) =>
        new(1, account, Now);

    private static UserAccount Account() =>
        new(
            1,
            Guid.Parse("6a293029-9c93-4c68-b720-d633616cfb0c"),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static AuthenticatedSessionBootstrapMaterial Material() =>
        new(
            1,
            Guid.Parse("844cf225-c6a2-4432-9c50-3df59462748f"),
            Guid.Parse("7e241331-a391-46e4-990e-cdbf7f02caef"),
            Guid.Parse("e903dc23-a06a-476b-814a-05472cdf5bc7"),
            Hash,
            Now.AddDays(30),
            Now.AddDays(29));

    private sealed class LeaseFactory(IAuthenticatedSessionBootstrapLease? lease) :
        IAuthenticatedSessionBootstrapLeaseFactory
    {
        public int CreateCalls { get; private set; }

        public ValueTask<IAuthenticatedSessionBootstrapLease?> CreateAsync(
            Guid userAccountId,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
        {
            CreateCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(lease);
        }
    }

    private sealed class Lease(
        AuthenticatedSessionBootstrapMaterial material,
        byte[] credentialBytes) : IAuthenticatedSessionBootstrapLease
    {
        private int committed;
        private int disposed;

        public AuthenticatedSessionBootstrapMaterial Material { get; } = material;
        public Secret Secret { get; } = new(credentialBytes);
        public IAuthenticatedSessionRefreshCredential Credential => Secret;
        public bool Committed => Volatile.Read(ref committed) != 0;
        public bool IsDisposed => Volatile.Read(ref disposed) != 0;
        public bool RolledBack => IsDisposed && !Committed;

        public void Commit() => Interlocked.Exchange(ref committed, 1);

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0)
            {
                Secret.Dispose();
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class Secret(byte[] source) :
        IAuthenticatedSessionRefreshCredential
    {
        private byte[]? bytes = source.ToArray();

        public int Length => bytes?.Length ?? 0;
        public bool IsCleared => bytes is null;

        public void CopyTo(Span<byte> destination)
        {
            var current = bytes;
            ObjectDisposedException.ThrowIf(current is null, this);
            if (destination.Length < current.Length)
            {
                throw new ArgumentException(
                    "Destination is too small.",
                    nameof(destination));
            }

            current.CopyTo(destination);
        }

        public void Dispose()
        {
            var current = Interlocked.Exchange(ref bytes, null);
            if (current is not null)
            {
                CryptographicOperations.ZeroMemory(current);
            }
        }
    }

    private sealed class Writer(UserAccount account) :
        IAuthenticatedSessionBootstrapWriter
    {
        private readonly Lock sync = new();
        private UserSession? session;
        private RefreshTokenRecord? refreshRecord;

        public bool FailBeforeCommit { get; init; }
        public int WriteCalls { get; private set; }
        public int SessionCount => session is null ? 0 : 1;
        public int RefreshRecordCount => refreshRecord is null ? 0 : 1;

        public ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
            AuthenticatedSessionBootstrapCommand command,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AuthenticatedSessionBootstrapPolicy.Validate(command);
            lock (sync)
            {
                WriteCalls++;
                if (FailBeforeCommit)
                {
                    throw new InvalidOperationException("injected failure");
                }

                if (account != command.ExpectedAccount)
                {
                    return ValueTask.FromResult(
                        AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable);
                }

                if (session is not null || refreshRecord is not null)
                {
                    return ValueTask.FromResult(
                        session == command.ProposedSession &&
                        refreshRecord == command.ProposedRefreshToken
                            ? AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied
                            : AuthenticatedSessionBootstrapWriteStatus.Conflict);
                }

                session = command.ProposedSession;
                refreshRecord = command.ProposedRefreshToken;
                return ValueTask.FromResult(
                    AuthenticatedSessionBootstrapWriteStatus.Created);
            }
        }
    }
}
