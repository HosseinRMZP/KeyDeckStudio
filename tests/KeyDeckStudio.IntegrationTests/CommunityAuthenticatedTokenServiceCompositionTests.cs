using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAuthenticatedTokenServiceCompositionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GeneratedKeysProduceExactPersistedHashAndValidTokenPair()
    {
        var hashBytes = RandomNumberGenerator.GetBytes(32);
        var signingKey = SigningKey();
        var hashKey = HashKey(hashBytes);
        var account = Account();
        var writer = new Writer(AuthenticatedSessionBootstrapWriteStatus.Created);
        await using var composition = Composition(
            new Lifetime(),
            writer,
            new SecurityReader(Security(account.Id)),
            signingKey,
            hashKey);

        await using var result = await composition.CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, result.Status);
        Assert.Equal(48, result.RefreshCredentialLength);
        Assert.InRange(result.AccessTokenLength, 64, 4096);
        var refresh = new byte[result.RefreshCredentialLength];
        var access = new byte[result.AccessTokenLength];
        result.CopyRefreshCredentialTo(refresh);
        result.CopyAccessTokenTo(access);
        var expectedHash = HMACSHA256.HashData(hashBytes, refresh);
        Assert.Equal(
            Convert.ToHexString(expectedHash),
            writer.Command!.ProposedRefreshToken.TokenHash);
        var validation = CommunityAccessTokenCodec.Validate(
            Encoding.UTF8.GetString(access),
            signingKey,
            Validation());
        Assert.Equal(CommunityAccessTokenValidationStatus.Valid, validation.Status);
        Assert.Equal(writer.Command.ProposedSession.Id, validation.Envelope!.SessionId);
        CryptographicOperations.ZeroMemory(refresh);
        CryptographicOperations.ZeroMemory(access);
        CryptographicOperations.ZeroMemory(expectedHash);
        CryptographicOperations.ZeroMemory(hashBytes);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task RejectedWriteReturnsNoCredentials(int statusValue)
    {
        var status = (AuthenticatedSessionBootstrapWriteStatus)statusValue;
        var account = Account();
        await using var composition = Composition(
            new Lifetime(),
            new Writer(status),
            new SecurityReader(Security(account.Id)),
            SigningKey(),
            HashKey(RandomNumberGenerator.GetBytes(32)));

        await using var result = await composition.CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(status, result.Status);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, result.AccessTokenLength);
    }

    [Fact]
    public async Task MissingSecurityStateFailsBeforePersistence()
    {
        var account = Account();
        var writer = new Writer(AuthenticatedSessionBootstrapWriteStatus.Created);
        await using var composition = Composition(
            new Lifetime(),
            writer,
            new SecurityReader(null),
            SigningKey(),
            HashKey(RandomNumberGenerator.GetBytes(32)));

        await using var result = await composition.CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Unavailable, result.Status);
        Assert.Equal(0, writer.Calls);
    }

    [Fact]
    public async Task ResultDisposalClearsBothCredentials()
    {
        var account = Account();
        await using var composition = Composition(
            new Lifetime(),
            new Writer(AuthenticatedSessionBootstrapWriteStatus.Created),
            new SecurityReader(Security(account.Id)),
            SigningKey(),
            HashKey(RandomNumberGenerator.GetBytes(32)));
        var result = await composition.CreateAsync(Request(account), CancellationToken.None);

        await result.DisposeAsync();

        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Throws<ObjectDisposedException>(
            () => result.CopyRefreshCredentialTo(new byte[48]));
        Assert.Throws<ObjectDisposedException>(
            () => result.CopyAccessTokenTo(new byte[4096]));
    }

    [Fact]
    public async Task DisposalReleasesRepositoryAndBothKeysExactlyOnce()
    {
        var lifetime = new Lifetime();
        var signingKey = SigningKey();
        var hashKey = HashKey(RandomNumberGenerator.GetBytes(32));
        var account = Account();
        var composition = Composition(
            lifetime,
            new Writer(AuthenticatedSessionBootstrapWriteStatus.Created),
            new SecurityReader(Security(account.Id)),
            signingKey,
            hashKey);

        await composition.DisposeAsync();
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(signingKey.IsDisposed);
        Assert.True(hashKey.IsDisposed);
        Assert.Equal(1, lifetime.DisposeCalls);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.CreateAsync(
                Request(account),
                CancellationToken.None));
    }

    [Fact]
    public async Task ProductionFactoryOwnsUnopenedRepositoryComposition()
    {
        using var connectionSecret = ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                "Host=db.keydeck.example;Port=5432;Database=keydeck;" +
                "Username=keydeck_api;Password=not-a-real-secret"));
        var handle = CommunityPostgreSqlDataSourceFactory.Build(
            connectionSecret,
            new CommunityIdentityPersistenceIntentConfiguration(
                Version: 1,
                Provider: CommunityIdentityPersistenceProvider.PostgreSql,
                ConnectionReference: new ProtectedConfigurationReference(
                    1,
                    ProtectedConfigurationReferenceKind.ManagedSecretStore,
                    "community/postgresql/current"),
                CommandTimeoutSeconds: 5,
                MaximumPoolSize: 20)).Handle!;
        var repository = CommunityIdentityRepositoryComposition.Create(handle);
        var signingKey = SigningKey();
        var hashKey = HashKey(RandomNumberGenerator.GetBytes(32));
        var composition = CommunityAuthenticatedTokenServiceComposition.Create(
            repository,
            signingKey,
            hashKey,
            new CommunityAccessTokenIssuanceOptions(
                new Uri("https://identity.example.test/"),
                new Uri("https://api.example.test/"),
                "signing_key_01"),
            new TimeSource(),
            new IdSource());

        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(repository.IsDisposed);
        Assert.True(handle.IsDisposed);
        Assert.True(signingKey.IsDisposed);
        Assert.True(hashKey.IsDisposed);
    }

    [Fact]
    public async Task CancellationDoesNotReadOrPersist()
    {
        var account = Account();
        var reader = new SecurityReader(Security(account.Id));
        var writer = new Writer(AuthenticatedSessionBootstrapWriteStatus.Created);
        await using var composition = Composition(
            new Lifetime(),
            writer,
            reader,
            SigningKey(),
            HashKey(RandomNumberGenerator.GetBytes(32)));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await composition.CreateAsync(
                Request(account),
                cancellation.Token));

        Assert.Equal(0, reader.Calls);
        Assert.Equal(0, writer.Calls);
    }

    [Fact]
    public async Task DiagnosticsRedactOwnedDependencies()
    {
        var account = Account();
        await using var composition = Composition(
            new Lifetime(),
            new Writer(AuthenticatedSessionBootstrapWriteStatus.Created),
            new SecurityReader(Security(account.Id)),
            SigningKey(),
            HashKey(RandomNumberGenerator.GetBytes(32)));

        var diagnostic = composition.ToString();

        Assert.Contains("Repository = [REDACTED]", diagnostic);
        Assert.Contains("SigningKey = [REDACTED]", diagnostic);
        Assert.Contains("RefreshHashKey = [REDACTED]", diagnostic);
        Assert.DoesNotContain(account.Id.ToString(), diagnostic);
    }

    private static CommunityAuthenticatedTokenServiceComposition Composition(
        Lifetime lifetime,
        IAuthenticatedSessionBootstrapWriter writer,
        IAuthenticatedAccountSecurityStateReader reader,
        CommunityEs256SigningKeyHandle signingKey,
        CommunityRefreshTokenHashKeyHandle hashKey) =>
        new(
            lifetime,
            writer,
            reader,
            signingKey,
            hashKey,
            new CommunityAccessTokenIssuanceOptions(
                new Uri("https://identity.example.test/"),
                new Uri("https://api.example.test/"),
                "signing_key_01"),
            new TimeSource(),
            new IdSource());

    private static AuthenticatedSessionBootstrapRequest Request(UserAccount account) =>
        new(IdentityContractValidator.CurrentVersion, account, Now);

    private static UserAccount Account() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static AccountSecurityState Security(Guid accountId) =>
        new(IdentityContractValidator.CurrentVersion, accountId, 7, Now.AddMinutes(-1));

    private static AccessTokenValidationContext Validation() =>
        new(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01",
            7,
            Now);

    private static CommunityEs256SigningKeyHandle SigningKey()
    {
        using var generated = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var payload = generated.ExportPkcs8PrivateKey();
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

    private static CommunityRefreshTokenHashKeyHandle HashKey(byte[] payload)
    {
        using var secret = ProtectedConfigurationSecret.Create(payload);
        return CommunityRefreshTokenHashKeyHandle.Create(secret).Handle!;
    }

    private sealed class Lifetime : IAsyncDisposable
    {
        public int DisposeCalls { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Writer(AuthenticatedSessionBootstrapWriteStatus status) :
        IAuthenticatedSessionBootstrapWriter
    {
        public int Calls { get; private set; }
        public AuthenticatedSessionBootstrapCommand? Command { get; private set; }

        public ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
            AuthenticatedSessionBootstrapCommand command,
            CancellationToken cancellationToken)
        {
            Calls++;
            Command = command;
            return ValueTask.FromResult(status);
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
