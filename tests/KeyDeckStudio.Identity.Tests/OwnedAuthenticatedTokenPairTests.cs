using System.Security.Cryptography;

namespace KeyDeckStudio.Identity.Tests;

public sealed class OwnedAuthenticatedTokenPairTests
{
    private const string Hash =
        "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private static readonly byte[] RefreshBytes =
        Enumerable.Range(1, 48).Select(value => (byte)value).ToArray();
    private static readonly byte[] AccessBytes =
        Enumerable.Range(65, 96).Select(value => (byte)value).ToArray();
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 11, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SuccessfulAtomicWriteTransfersBothCredentials()
    {
        var account = Account();
        var refresh = new RefreshLease(Material(), RefreshBytes);
        var issuer = new AccessIssuer(AccessBytes);
        var writer = new Writer();

        await using var result = await Coordinator(
            new RefreshFactory(refresh),
            issuer,
            writer).CreateAsync(Request(account), CancellationToken.None);

        var refreshCopy = new byte[result.RefreshCredentialLength];
        var accessCopy = new byte[result.AccessTokenLength];
        result.CopyRefreshCredentialTo(refreshCopy);
        result.CopyAccessTokenTo(accessCopy);
        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, result.Status);
        Assert.Equal(RefreshBytes, refreshCopy);
        Assert.Equal(AccessBytes, accessCopy);
        Assert.True(refresh.Committed);
        Assert.Equal(1, writer.WriteCalls);
    }

    [Fact]
    public async Task ResultDisposalClearsBothCredentials()
    {
        var account = Account();
        var refresh = new RefreshLease(Material(), RefreshBytes);
        var issuer = new AccessIssuer(AccessBytes);
        var result = await Coordinator(
            new RefreshFactory(refresh),
            issuer,
            new Writer()).CreateAsync(Request(account), CancellationToken.None);

        await result.DisposeAsync();
        await result.DisposeAsync();

        Assert.True(refresh.Secret.IsCleared);
        Assert.True(issuer.LastLease!.Secret.IsCleared);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, result.AccessTokenLength);
    }

    [Fact]
    public async Task AccessIssuanceFailureClearsRefreshAndSkipsWriter()
    {
        var account = Account();
        var refresh = new RefreshLease(Material(), RefreshBytes);
        var writer = new Writer();

        await using var result = await Coordinator(
            new RefreshFactory(refresh),
            new AccessIssuer(null),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.True(refresh.Secret.IsCleared);
        Assert.False(refresh.Committed);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task MismatchedAccessLeaseClearsBothAndSkipsWriter()
    {
        var account = Account();
        var refresh = new RefreshLease(Material(), RefreshBytes);
        var issuer = new AccessIssuer(AccessBytes) { WrongSession = true };
        var writer = new Writer();

        await using var result = await Coordinator(
            new RefreshFactory(refresh),
            issuer,
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.True(refresh.Secret.IsCleared);
        Assert.True(issuer.LastLease!.Secret.IsCleared);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task WriterFailureClearsBothWithoutCommittingRefresh()
    {
        var account = Account();
        var refresh = new RefreshLease(Material(), RefreshBytes);
        var issuer = new AccessIssuer(AccessBytes);

        await using var result = await Coordinator(
            new RefreshFactory(refresh),
            issuer,
            new Writer { Failure = true }).CreateAsync(
                Request(account),
                CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.False(refresh.Committed);
        Assert.True(refresh.Secret.IsCleared);
        Assert.True(issuer.LastLease!.Secret.IsCleared);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public async Task InactiveAccountCallsNoDependency(UserAccountStatus status)
    {
        var account = Account() with { Status = status };
        var factory = new RefreshFactory(
            new RefreshLease(Material(), RefreshBytes));
        var issuer = new AccessIssuer(AccessBytes);
        var writer = new Writer();

        await using var result = await Coordinator(
            factory,
            issuer,
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable,
            result.Status);
        Assert.Equal(0, factory.CreateCalls);
        Assert.Equal(0, issuer.IssueCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task PreCancellationCallsNoDependency()
    {
        var account = Account();
        var factory = new RefreshFactory(
            new RefreshLease(Material(), RefreshBytes));
        var issuer = new AccessIssuer(AccessBytes);
        var writer = new Writer();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(factory, issuer, writer).CreateAsync(
                Request(account),
                cancellation.Token));

        Assert.Equal(0, factory.CreateCalls);
        Assert.Equal(0, issuer.IssueCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task DiagnosticsRedactBothCredentialsAndIds()
    {
        var account = Account();
        var material = Material();
        var result = await Coordinator(
            new RefreshFactory(new RefreshLease(material, RefreshBytes)),
            new AccessIssuer(AccessBytes),
            new Writer()).CreateAsync(Request(account), CancellationToken.None);

        var text = result.ToString();
        await result.DisposeAsync();

        Assert.DoesNotContain(Hash, text, StringComparison.Ordinal);
        Assert.DoesNotContain(
            material.SessionId.ToString(),
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            Convert.ToHexString(AccessBytes),
            text,
            StringComparison.Ordinal);
    }

    private static OwnedAuthenticatedTokenPairCoordinator Coordinator(
        IAuthenticatedSessionBootstrapLeaseFactory refreshFactory,
        IAuthenticatedAccessTokenIssuer issuer,
        IAuthenticatedSessionBootstrapWriter writer) =>
        new(refreshFactory, issuer, writer);

    private static AuthenticatedSessionBootstrapRequest Request(UserAccount account) =>
        new(1, account, Now);

    private static UserAccount Account() =>
        new(1, Guid.NewGuid(), UserAccountStatus.Active, Now.AddDays(-1), Now);

    private static AuthenticatedSessionBootstrapMaterial Material() =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Hash,
            Now.AddDays(30),
            Now.AddDays(29));

    private sealed class RefreshFactory(IAuthenticatedSessionBootstrapLease lease) :
        IAuthenticatedSessionBootstrapLeaseFactory
    {
        public int CreateCalls { get; private set; }

        public ValueTask<IAuthenticatedSessionBootstrapLease?> CreateAsync(
            Guid userAccountId,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
        {
            CreateCalls++;
            return ValueTask.FromResult<IAuthenticatedSessionBootstrapLease?>(lease);
        }
    }

    private sealed class AccessIssuer(byte[]? bytes) : IAuthenticatedAccessTokenIssuer
    {
        public int IssueCalls { get; private set; }
        public bool WrongSession { get; init; }
        public AccessLease? LastLease { get; private set; }

        public ValueTask<IAuthenticatedAccessTokenLease?> IssueAsync(
            UserAccount account,
            UserSession proposedSession,
            CancellationToken cancellationToken)
        {
            IssueCalls++;
            if (bytes is null)
            {
                return ValueTask.FromResult<IAuthenticatedAccessTokenLease?>(null);
            }

            LastLease = new AccessLease(
                account.Id,
                WrongSession ? Guid.NewGuid() : proposedSession.Id,
                proposedSession.CreatedAt.AddMinutes(15),
                bytes);
            return ValueTask.FromResult<IAuthenticatedAccessTokenLease?>(LastLease);
        }
    }

    private sealed class Writer : IAuthenticatedSessionBootstrapWriter
    {
        public int WriteCalls { get; private set; }
        public bool Failure { get; init; }

        public ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
            AuthenticatedSessionBootstrapCommand command,
            CancellationToken cancellationToken)
        {
            WriteCalls++;
            if (Failure)
            {
                throw new InvalidOperationException("injected failure");
            }

            return ValueTask.FromResult(
                AuthenticatedSessionBootstrapWriteStatus.Created);
        }
    }

    private sealed class RefreshLease(
        AuthenticatedSessionBootstrapMaterial material,
        byte[] bytes) : IAuthenticatedSessionBootstrapLease
    {
        public AuthenticatedSessionBootstrapMaterial Material { get; } = material;
        public Secret Secret { get; } = new(bytes);
        public IAuthenticatedSessionRefreshCredential Credential => Secret;
        public bool Committed { get; private set; }

        public void Commit() => Committed = true;

        public ValueTask DisposeAsync()
        {
            Secret.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class AccessLease(
        Guid accountId,
        Guid sessionId,
        DateTimeOffset expiresAt,
        byte[] bytes) : IAuthenticatedAccessTokenLease
    {
        public Guid UserAccountId { get; } = accountId;
        public Guid SessionId { get; } = sessionId;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public Secret Secret { get; } = new(bytes);
        public IAuthenticatedAccessTokenSecret Token => Secret;

        public ValueTask DisposeAsync()
        {
            Secret.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Secret(byte[] source) :
        IAuthenticatedSessionRefreshCredential,
        IAuthenticatedAccessTokenSecret
    {
        private byte[]? bytes = source.ToArray();

        public int Length => bytes?.Length ?? 0;
        public bool IsCleared => bytes is null;

        public void CopyTo(Span<byte> destination)
        {
            var current = bytes;
            ObjectDisposedException.ThrowIf(current is null, this);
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
}
