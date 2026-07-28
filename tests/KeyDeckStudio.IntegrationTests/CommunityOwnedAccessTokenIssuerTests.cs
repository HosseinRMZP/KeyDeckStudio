using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityOwnedAccessTokenIssuerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CanonicalIssuerReturnsOwnedValidatedToken()
    {
        using var key = Key();
        var account = Account();
        var session = Session(account.Id);
        var adapter = Adapter(key, new SecurityReader(Security(account.Id)));

        await using var lease = await adapter.IssueAsync(
            account,
            session,
            CancellationToken.None);

        Assert.NotNull(lease);
        var bytes = new byte[lease.Token.Length];
        lease.Token.CopyTo(bytes);
        var token = Encoding.UTF8.GetString(bytes);
        var validation = CommunityAccessTokenCodec.Validate(
            token,
            key,
            Validation());
        Assert.Equal(CommunityAccessTokenValidationStatus.Valid, validation.Status);
        Assert.Equal(account.Id, lease.UserAccountId);
        Assert.Equal(session.Id, lease.SessionId);
        Assert.Equal(Now.AddMinutes(15), lease.ExpiresAt);
        CryptographicOperations.ZeroMemory(bytes);
    }

    [Fact]
    public async Task SessionExpiryBoundsOwnedLeaseAndSignedClaim()
    {
        using var key = Key();
        var account = Account();
        var session = Session(account.Id) with { ExpiresAt = Now.AddMinutes(3) };

        await using var lease = await Adapter(
            key,
            new SecurityReader(Security(account.Id))).IssueAsync(
                account,
                session,
                CancellationToken.None);

        Assert.NotNull(lease);
        Assert.Equal(session.ExpiresAt, lease.ExpiresAt);
    }

    [Fact]
    public async Task MissingOrForeignSecurityStateFailsClosed()
    {
        using var key = Key();
        var account = Account();
        var session = Session(account.Id);

        Assert.Null(await Adapter(key, new SecurityReader(null)).IssueAsync(
            account,
            session,
            CancellationToken.None));
        Assert.Null(await Adapter(
            key,
            new SecurityReader(Security(Guid.NewGuid()))).IssueAsync(
                account,
                session,
                CancellationToken.None));
    }

    [Fact]
    public async Task DisposedSignerReturnsNoLease()
    {
        using var key = Key();
        var adapter = Adapter(key, new SecurityReader(Security(Account().Id)));
        key.Dispose();
        var account = Account();

        Assert.Null(await adapter.IssueAsync(
            account,
            Session(account.Id),
            CancellationToken.None));
    }

    [Fact]
    public async Task CancellationSkipsSecurityRead()
    {
        using var key = Key();
        var reader = new SecurityReader(Security(Account().Id));
        var account = Account();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Adapter(key, reader).IssueAsync(
                account,
                Session(account.Id),
                cancellation.Token));

        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task DisposalMakesOwnedBytesUnavailable()
    {
        using var key = Key();
        var account = Account();
        var lease = await Adapter(
            key,
            new SecurityReader(Security(account.Id))).IssueAsync(
                account,
                Session(account.Id),
                CancellationToken.None);
        Assert.NotNull(lease);

        await lease.DisposeAsync();

        Assert.Equal(0, lease.Token.Length);
        Assert.Throws<ObjectDisposedException>(
            () => lease.Token.CopyTo(new byte[128]));
    }

    private static CommunityOwnedAccessTokenIssuer Adapter(
        CommunityEs256SigningKeyHandle key,
        IAuthenticatedAccountSecurityStateReader reader) =>
        new(
            new CommunityAccessTokenIssuanceCoordinator(
                new CommunityAccessTokenIssuanceOptions(
                    new Uri("https://identity.example.test/"),
                    new Uri("https://api.example.test/"),
                    "signing_key_01"),
                new TimeSource(),
                new IdSource(),
                key),
            reader,
            Now);

    private static UserAccount Account() =>
        new(1, Guid.Parse("cbe80622-9a9d-4c20-940a-a43474fe2734"),
            UserAccountStatus.Active, Now.AddDays(-1), Now.AddMinutes(-1));

    private static UserSession Session(Guid accountId) =>
        new(1, Guid.NewGuid(), accountId, Guid.NewGuid(),
            Now.AddMinutes(-1), Now.AddHours(1), null);

    private static AccountSecurityState Security(Guid accountId) =>
        new(1, accountId, 4, Now.AddMinutes(-1));

    private static AccessTokenValidationContext Validation() =>
        new(1, new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"), "signing_key_01", 4, Now);

    private static CommunityEs256SigningKeyHandle Key()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var payload = key.ExportPkcs8PrivateKey();
        try
        {
            using var secret = ProtectedConfigurationSecret.Create(payload);
            return CommunityEs256SigningKeyHandle.Create(secret).Handle!;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    private sealed class SecurityReader(AccountSecurityState? state) :
        IAuthenticatedAccountSecurityStateReader
    {
        public int Calls { get; private set; }

        public ValueTask<AccountSecurityState?> GetAsync(
            Guid userAccountId,
            CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(state);
        }
    }

    private sealed class TimeSource : ICommunityAccessTokenTimeSource
    {
        public DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class IdSource : ICommunityAccessTokenIdSource
    {
        public Guid CreateTokenId() => Guid.NewGuid();
    }
}
