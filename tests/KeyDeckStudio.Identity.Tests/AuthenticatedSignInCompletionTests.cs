using System.Security.Cryptography;

namespace KeyDeckStudio.Identity.Tests;

public sealed class AuthenticatedSignInCompletionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 17, 0, 0, TimeSpan.Zero);
    private static readonly byte[] RefreshBytes = Enumerable.Range(1, 48)
        .Select(value => (byte)value).ToArray();
    private static readonly byte[] AccessBytes = Enumerable.Range(65, 96)
        .Select(value => (byte)value).ToArray();

    [Fact]
    public async Task ValidOwnedAccountTransfersExactTokenPair()
    {
        var account = Account();
        var accountLease = new AccountLease(account, Now);
        var pair = SuccessfulPair(account.Id);
        var service = new TokenService(pair);

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(accountLease, CancellationToken.None);

        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Completed,
            result.Status);
        Assert.True(accountLease.IsDisposed);
        Assert.Equal(account, service.Request!.Account);
        Assert.Equal(Now, service.Request.AuthenticatedAt);
        var refresh = new byte[result.RefreshCredentialLength];
        var access = new byte[result.AccessTokenLength];
        result.CopyRefreshCredentialTo(refresh);
        result.CopyAccessTokenTo(access);
        Assert.Equal(RefreshBytes, refresh);
        Assert.Equal(AccessBytes, access);
        CryptographicOperations.ZeroMemory(refresh);
        CryptographicOperations.ZeroMemory(access);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public async Task InactiveAccountFailsGenericallyWithoutTokenCall(
        UserAccountStatus status)
    {
        var lease = new AccountLease(Account() with { Status = status }, Now);
        var service = new TokenService(SuccessfulPair(Account().Id));

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(lease, CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Equal(0, service.Calls);
        Assert.True(lease.IsDisposed);
        await service.Pair.DisposeAsync();
    }

    [Fact]
    public async Task InvalidAccountTimelineFailsGenerically()
    {
        var account = Account() with { UpdatedAt = Now.AddSeconds(1) };
        var lease = new AccountLease(account, Now);
        var service = new TokenService(SuccessfulPair(account.Id));

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(lease, CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, service.Calls);
        Assert.True(lease.IsDisposed);
        await service.Pair.DisposeAsync();
    }

    [Fact]
    public async Task RejectedTokenPairIsDisposedAndMappedToOneFailure()
    {
        var lease = new AccountLease(Account(), Now);
        var pair = FailedPair(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable);
        var service = new TokenService(pair);

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(lease, CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, pair.RefreshCredentialLength);
        Assert.Equal(0, pair.AccessTokenLength);
        Assert.True(lease.IsDisposed);
    }

    [Fact]
    public async Task TokenServiceExceptionFailsGenerically()
    {
        var lease = new AccountLease(Account(), Now);
        var service = new TokenService(SuccessfulPair(Account().Id))
        {
            Throw = true,
        };

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(lease, CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.True(lease.IsDisposed);
        await service.Pair.DisposeAsync();
    }

    [Fact]
    public async Task PreCancellationDisposesAccountAndSkipsTokenCall()
    {
        var lease = new AccountLease(Account(), Now);
        var service = new TokenService(SuccessfulPair(Account().Id));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(lease, cancellation.Token));

        Assert.True(lease.IsDisposed);
        Assert.Equal(0, service.Calls);
        await service.Pair.DisposeAsync();
    }

    [Fact]
    public async Task AccountDisposalFailureClearsSuccessfulPair()
    {
        var account = Account();
        var lease = new AccountLease(account, Now) { ThrowOnDispose = true };
        var pair = SuccessfulPair(account.Id);
        var service = new TokenService(pair);

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(service)
                .CompleteAsync(lease, CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, pair.RefreshCredentialLength);
        Assert.Equal(0, pair.AccessTokenLength);
    }

    [Fact]
    public async Task CompletionResultDisposalClearsBothCredentials()
    {
        var account = Account();
        var pair = SuccessfulPair(account.Id);
        var result = await new AuthenticatedSignInCompletionCoordinator(
            new TokenService(pair)).CompleteAsync(
                new AccountLease(account, Now),
                CancellationToken.None);

        await result.DisposeAsync();
        await result.DisposeAsync();

        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Throws<ObjectDisposedException>(
            () => result.CopyAccessTokenTo(new byte[128]));
    }

    [Fact]
    public async Task AlreadyDisposedSuccessfulPairFailsGenerically()
    {
        var account = Account();
        var pair = SuccessfulPair(account.Id);
        await pair.DisposeAsync();

        await using var result =
            await new AuthenticatedSignInCompletionCoordinator(
                new TokenService(pair)).CompleteAsync(
                    new AccountLease(account, Now),
                    CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, result.AccessTokenLength);
    }

    [Fact]
    public async Task DiagnosticsRedactAccountAndCredentials()
    {
        var account = Account();
        var result = await new AuthenticatedSignInCompletionCoordinator(
            new TokenService(SuccessfulPair(account.Id))).CompleteAsync(
                new AccountLease(account, Now),
                CancellationToken.None);

        var text = result.ToString();
        await result.DisposeAsync();

        Assert.DoesNotContain(account.Id.ToString(), text);
        Assert.DoesNotContain(Convert.ToHexString(AccessBytes), text);
        Assert.Contains("AccessToken = [REDACTED]", text);
    }

    private static UserAccount Account() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static OwnedAuthenticatedTokenPairResult SuccessfulPair(
        Guid accountId)
    {
        var sessionId = Guid.NewGuid();
        var refresh = new RefreshLease(RefreshBytes);
        var session = new OwnedAuthenticatedSessionBootstrapResult(
            AuthenticatedSessionBootstrapWriteStatus.Created,
            sessionId,
            Guid.NewGuid(),
            refresh);
        var access = new AccessLease(
            accountId,
            sessionId,
            Now.AddMinutes(15),
            AccessBytes);
        return new OwnedAuthenticatedTokenPairResult(session, access);
    }

    private static OwnedAuthenticatedTokenPairResult FailedPair(
        AuthenticatedSessionBootstrapWriteStatus status) =>
        new(
            new OwnedAuthenticatedSessionBootstrapResult(
                status,
                null,
                null,
                null),
            null);

    private sealed class AccountLease(
        UserAccount account,
        DateTimeOffset authenticatedAt) : IAuthenticatedAccountLease
    {
        public UserAccount Account { get; } = account;
        public DateTimeOffset AuthenticatedAt { get; } = authenticatedAt;
        public bool IsDisposed { get; private set; }
        public bool ThrowOnDispose { get; init; }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ThrowOnDispose
                ? ValueTask.FromException(
                    new InvalidOperationException("injected disposal failure"))
                : ValueTask.CompletedTask;
        }
    }

    private sealed class TokenService(OwnedAuthenticatedTokenPairResult pair) :
        IAuthenticatedTokenPairService
    {
        public OwnedAuthenticatedTokenPairResult Pair { get; } = pair;
        public int Calls { get; private set; }
        public bool Throw { get; init; }
        public AuthenticatedSessionBootstrapRequest? Request { get; private set; }

        public ValueTask<OwnedAuthenticatedTokenPairResult> CreateAsync(
            AuthenticatedSessionBootstrapRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Request = request;
            if (Throw)
            {
                throw new InvalidOperationException("injected failure");
            }

            return ValueTask.FromResult(Pair);
        }
    }

    private sealed class RefreshLease(byte[] source) :
        IAuthenticatedSessionBootstrapLease
    {
        private readonly Secret secret = new(source);

        public AuthenticatedSessionBootstrapMaterial Material =>
            throw new NotSupportedException();
        public IAuthenticatedSessionRefreshCredential Credential => secret;
        public void Commit()
        {
        }

        public ValueTask DisposeAsync()
        {
            secret.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class AccessLease(
        Guid accountId,
        Guid sessionId,
        DateTimeOffset expiresAt,
        byte[] source) : IAuthenticatedAccessTokenLease
    {
        private readonly Secret secret = new(source);

        public Guid UserAccountId { get; } = accountId;
        public Guid SessionId { get; } = sessionId;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public IAuthenticatedAccessTokenSecret Token => secret;

        public ValueTask DisposeAsync()
        {
            secret.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Secret(byte[] source) :
        IAuthenticatedSessionRefreshCredential,
        IAuthenticatedAccessTokenSecret
    {
        private byte[]? bytes = source.ToArray();
        public int Length => bytes?.Length ?? 0;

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
