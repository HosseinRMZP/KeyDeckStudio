using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAuthenticatedSignInCompositionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AcceptedEmailUsesOwnedTokenService()
    {
        var account = Account();
        var reader = new Reader(account);
        var writer = new Writer();
        await using var composition = Composition(reader, writer);

        await using var result = await composition.CompleteEmailAsync(
            EmailResult(account.Id),
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Completed, result.Status);
        Assert.InRange(result.AccessTokenLength, 64, 4096);
        Assert.Equal(48, result.RefreshCredentialLength);
        Assert.Equal(1, reader.Calls);
        Assert.Equal(account.Id, writer.Command!.ExpectedAccount.Id);
    }

    [Fact]
    public async Task AcceptedExternalIdentityUsesSameOwnedTokenService()
    {
        var account = Account();
        var reader = new Reader(null);
        var writer = new Writer();
        await using var composition = Composition(reader, writer);

        await using var result =
            await composition.CompleteExternalIdentityAsync(
                ExternalResult(account),
                Now,
                CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Completed, result.Status);
        Assert.Equal(0, reader.Calls);
        Assert.Equal(account.Id, writer.Command!.ExpectedAccount.Id);
    }

    [Fact]
    public async Task RejectedAuthenticationProducesNoTokenMaterial()
    {
        var reader = new Reader(Account());
        var writer = new Writer();
        await using var composition = Composition(reader, writer);
        var rejected = EmailResult(Guid.NewGuid()) with
        {
            Status = EmailSignInStatus.Rejected,
            UserAccountId = null,
        };

        await using var result = await composition.CompleteEmailAsync(
            rejected,
            Now,
            CancellationToken.None);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.Equal(0, reader.Calls);
        Assert.Equal(0, writer.Calls);
    }

    [Fact]
    public async Task DisposalOwnsRepositoryAndBothKeysExactlyOnce()
    {
        var lifetime = new Lifetime();
        var signingKey = SigningKey();
        var hashKey = HashKey();
        var tokenService = TokenService(
            lifetime,
            new Writer(),
            signingKey,
            hashKey);
        var composition = new CommunityAuthenticatedSignInComposition(
            new Reader(Account()),
            tokenService);

        await composition.DisposeAsync();
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(tokenService.IsDisposed);
        Assert.True(signingKey.IsDisposed);
        Assert.True(hashKey.IsDisposed);
        Assert.Equal(1, lifetime.DisposeCalls);
    }

    [Fact]
    public async Task ProductionFactoryOwnsUnopenedRepositoryAndKeys()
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
        var hashKey = HashKey();
        var composition = CommunityAuthenticatedSignInComposition.Create(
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
    public async Task CapturedCompositionRejectsWorkAfterDisposal()
    {
        var account = Account();
        var composition = Composition(new Reader(account), new Writer());
        await composition.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.CompleteEmailAsync(
                EmailResult(account.Id),
                Now,
                CancellationToken.None));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.CompleteExternalIdentityAsync(
                ExternalResult(account),
                Now,
                CancellationToken.None));
    }

    [Fact]
    public async Task PreCancellationDoesNotReadOrPersist()
    {
        var account = Account();
        var reader = new Reader(account);
        var writer = new Writer();
        await using var composition = Composition(reader, writer);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await composition.CompleteEmailAsync(
                EmailResult(account.Id),
                Now,
                cancellation.Token));

        Assert.Equal(0, reader.Calls);
        Assert.Equal(0, writer.Calls);
    }

    [Fact]
    public async Task DiagnosticsRedactOwnedState()
    {
        await using var composition = Composition(
            new Reader(Account()),
            new Writer());

        var diagnostic = composition.ToString();

        Assert.Contains("Repository = [REDACTED]", diagnostic);
        Assert.Contains("SigningKey = [REDACTED]", diagnostic);
        Assert.Contains("RefreshHashKey = [REDACTED]", diagnostic);
        Assert.Contains("TokenService = [REDACTED]", diagnostic);
    }

    private static CommunityAuthenticatedSignInComposition Composition(
        IEmailSignInAccountReader reader,
        Writer writer)
        => new(
            reader,
            TokenService(
                new Lifetime(),
                writer,
                SigningKey(),
                HashKey()));

    private static CommunityAuthenticatedTokenServiceComposition TokenService(
        Lifetime lifetime,
        Writer writer,
        CommunityEs256SigningKeyHandle signingKey,
        CommunityRefreshTokenHashKeyHandle hashKey) =>
        new(
            lifetime,
            writer,
            new SecurityReader(),
            signingKey,
            hashKey,
            new CommunityAccessTokenIssuanceOptions(
                new Uri("https://identity.example.test/"),
                new Uri("https://api.example.test/"),
                "signing_key_01"),
            new TimeSource(),
            new IdSource());

    private static EmailSignInResult EmailResult(Guid accountId) =>
        new(
            EmailSignInStatus.Authenticated,
            accountId,
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                IdentityPublicOutcome.Accepted,
                null));

    private static CreateOrLinkIdentityResult ExternalResult(
        UserAccount account) =>
        new(
            AccountLinkDecision.Allowed,
            true,
            account,
            new AccountIdentityLink(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                account.Id,
                new ExternalIdentityKey(
                    IdentityContractValidator.CurrentVersion,
                    new Uri("https://accounts.example.test/"),
                    "subject_123"),
                Now));

    private static UserAccount Account() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static AccountSecurityState Security(Guid accountId) =>
        new(
            IdentityContractValidator.CurrentVersion,
            accountId,
            7,
            Now.AddMinutes(-1));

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

    private static CommunityRefreshTokenHashKeyHandle HashKey()
    {
        var payload = RandomNumberGenerator.GetBytes(32);
        try
        {
            using var secret = ProtectedConfigurationSecret.Create(payload);
            return CommunityRefreshTokenHashKeyHandle.Create(secret).Handle!;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    private sealed class Reader(UserAccount? account) :
        IEmailSignInAccountReader
    {
        public UserAccount? Account { get; } = account;
        public int Calls { get; private set; }

        public ValueTask<UserAccount?> FindByIdAsync(
            Guid userAccountId,
            CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(Account);
        }
    }

    private sealed class Writer : IAuthenticatedSessionBootstrapWriter
    {
        public int Calls { get; private set; }
        public AuthenticatedSessionBootstrapCommand? Command { get; private set; }

        public ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
            AuthenticatedSessionBootstrapCommand command,
            CancellationToken cancellationToken)
        {
            Calls++;
            Command = command;
            return ValueTask.FromResult(
                AuthenticatedSessionBootstrapWriteStatus.Created);
        }
    }

    private sealed class SecurityReader :
        IAuthenticatedAccountSecurityStateReader
    {
        public ValueTask<AccountSecurityState?> GetAsync(
            Guid userAccountId,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult<AccountSecurityState?>(
                Security(userAccountId));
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

    private sealed class TimeSource : ICommunityAccessTokenTimeSource
    {
        public DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class IdSource : ICommunityAccessTokenIdSource
    {
        public Guid CreateTokenId() => Guid.NewGuid();
    }
}
