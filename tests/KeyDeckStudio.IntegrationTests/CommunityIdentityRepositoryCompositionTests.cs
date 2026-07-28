using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityRepositoryCompositionTests
{
    [Fact]
    public async Task CreateOwnsUnopenedHandleAndExposesCompleteRepository()
    {
        using var secret = Secret();
        var built = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());
        var handle = Assert.IsType<CommunityPostgreSqlDataSourceHandle>(built.Handle);
        await using var composition = CommunityIdentityRepositoryComposition.Create(handle);

        Assert.IsAssignableFrom<IIdentityWorkflowRepository>(composition.Repository);
        Assert.IsAssignableFrom<IAuthenticatedSessionBootstrapWriter>(
            composition.SessionBootstrapWriter);
        Assert.IsAssignableFrom<IAuthenticatedAccountSecurityStateReader>(
            composition.AccountSecurityStateReader);
        Assert.False(composition.IsDisposed);
        Assert.False(handle.IsDisposed);
    }

    [Fact]
    public async Task DisposeReleasesProviderOwnedStateExactlyOnce()
    {
        using var secret = Secret();
        var handle = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent()).Handle!;
        var composition = CommunityIdentityRepositoryComposition.Create(handle);

        await composition.DisposeAsync();
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(handle.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => composition.Repository);
        Assert.Throws<ObjectDisposedException>(
            () => composition.SessionBootstrapWriter);
        Assert.Throws<ObjectDisposedException>(
            () => composition.AccountSecurityStateReader);
    }

    [Fact]
    public async Task CapturedNewAdaptersCannotCreateContextAfterDisposal()
    {
        using var secret = Secret();
        var handle = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent()).Handle!;
        var composition = CommunityIdentityRepositoryComposition.Create(handle);
        var writer = composition.SessionBootstrapWriter;
        var securityReader = composition.AccountSecurityStateReader;
        await composition.DisposeAsync();
        var account = new UserAccount(
            1,
            Guid.NewGuid(),
            UserAccountStatus.Active,
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow);
        var session = new UserSession(
            1,
            Guid.NewGuid(),
            account.Id,
            Guid.NewGuid(),
            account.UpdatedAt,
            account.UpdatedAt.AddDays(30),
            null);
        var command = new AuthenticatedSessionBootstrapCommand(
            1,
            account,
            session,
            new RefreshTokenRecord(
                1,
                Guid.NewGuid(),
                session.Id,
                session.TokenFamilyId,
                new string('a', 48),
                session.CreatedAt,
                session.CreatedAt.AddDays(29),
                null,
                null,
                null));

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await securityReader.GetAsync(
                account.Id,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await writer.CreateAsync(
                command,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CapturedRepositoryCannotCreateContextAfterCompositionDisposal()
    {
        using var secret = Secret();
        var handle = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent()).Handle!;
        var composition = CommunityIdentityRepositoryComposition.Create(handle);
        var repository = composition.Repository;
        await composition.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await repository.GetAccountAsync(
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DiagnosticsNeverExposeConnectionMaterial()
    {
        using var secret = Secret();
        var handle = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent()).Handle!;
        await using var composition = CommunityIdentityRepositoryComposition.Create(handle);

        var text = composition.ToString();

        Assert.Contains("DataSource = [REDACTED]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("db.keydeck.example", text, StringComparison.Ordinal);
        Assert.DoesNotContain("not-a-real-secret", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateRejectsAlreadyDisposedHandle()
    {
        using var secret = Secret();
        var handle = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent()).Handle!;
        await handle.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(
            () => CommunityIdentityRepositoryComposition.Create(handle));
    }

    private static ProtectedConfigurationSecret Secret() =>
        ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                "Host=db.keydeck.example;Port=5432;Database=keydeck;" +
                "Username=keydeck_api;Password=not-a-real-secret"));

    private static CommunityIdentityPersistenceIntentConfiguration Intent() =>
        new(
            Version: 1,
            Provider: CommunityIdentityPersistenceProvider.PostgreSql,
            ConnectionReference: new ProtectedConfigurationReference(
                1,
                ProtectedConfigurationReferenceKind.ManagedSecretStore,
                "community/postgresql/current"),
            CommandTimeoutSeconds: 5,
            MaximumPoolSize: 20);
}
