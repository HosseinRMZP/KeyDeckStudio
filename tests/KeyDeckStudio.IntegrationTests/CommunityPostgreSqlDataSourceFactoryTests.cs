using System.Data;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityPostgreSqlDataSourceFactoryTests
{
    [Fact]
    public async Task MinimalProtectedPayloadBuildsHardenedUnopenedProviderOptions()
    {
        using var secret = Secret(
            "Host=db.keydeck.example;Port=5432;Database=keydeck;Username=keydeck_api;Password=not-a-real-secret");
        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());
        await using var handle = result.Handle;

        Assert.Equal(CommunityPostgreSqlDataSourceBuildFailure.None, result.Failure);
        Assert.True(result.IsValid);
        Assert.NotNull(handle);
        Assert.False(handle.IsDisposed);
        Assert.False(secret.IsDisposed);
        Assert.Equal(
            new CommunityPostgreSqlSecurityOptions(
                VerifyServerCertificateAndHost: true,
                CheckCertificateRevocation: false,
                SensitiveParameterLoggingEnabled: false,
                DetailedServerErrorsEnabled: false,
                PoolingEnabled: true,
                MaximumPoolSize: 20,
                ConnectionTimeoutSeconds: 5,
                CommandTimeoutSeconds: 5,
                CancellationTimeoutMilliseconds: 1000),
            handle.SecurityOptions);

        using var context = new KeyDeckStudio.Community.Persistence.CommunityIdentityDbContext(
            handle.CreateDbContextOptions());
        var connection = context.Database.GetDbConnection();
        Assert.Equal(ConnectionState.Closed, connection.State);
        var configured = new NpgsqlConnectionStringBuilder(connection.ConnectionString);
        Assert.Equal(SslMode.VerifyFull, configured.SslMode);
        Assert.Equal(GssEncryptionMode.Disable, configured.GssEncryptionMode);
        Assert.False(configured.CheckCertificateRevocation);
        Assert.False(configured.LogParameters);
        Assert.False(configured.IncludeErrorDetail);
        Assert.False(configured.IncludeFailedBatchedCommand);
        Assert.False(configured.PersistSecurityInfo);
        Assert.True(configured.Pooling);
        Assert.Equal(0, configured.MinPoolSize);
        Assert.Equal(20, configured.MaxPoolSize);
        Assert.Equal(5, configured.Timeout);
        Assert.Equal(5, configured.CommandTimeout);
        Assert.Equal(1000, configured.CancellationTimeout);
        Assert.False(configured.NoResetOnClose);
        Assert.False(configured.Enlist);
        Assert.False(configured.LoadBalanceHosts);
        Assert.True(string.IsNullOrEmpty(configured.Password));
        configured.Clear();
    }

    [Theory]
    [InlineData("SSL Mode=Disable")]
    [InlineData("Include Error Detail=true")]
    [InlineData("Log Parameters=true")]
    [InlineData("Options=-c search_path=public")]
    [InlineData("Passfile=C:\\temp\\pgpass")]
    [InlineData("Root Certificate=C:\\temp\\root.crt")]
    [InlineData("Search Path=public")]
    [InlineData("Load Balance Hosts=true")]
    public void UnreviewedOrSecuritySettingInProtectedPayloadFailsClosed(string extra)
    {
        using var secret = Secret(BasePayload() + ";" + extra);

        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());

        Assert.False(result.IsValid);
        Assert.Null(result.Handle);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("db1.example,db2.example")]
    [InlineData("/var/run/postgresql")]
    [InlineData("db host.example")]
    public void LocalIpMultiHostOrMalformedHostFailsClosed(string host)
    {
        using var secret = Secret(BasePayload(host));

        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("Database=", "Username=keydeck_api", "Password=x")]
    [InlineData("Database=keydeck", "Username=", "Password=x")]
    [InlineData("Database=keydeck", "Username=keydeck_api", "Password=")]
    [InlineData("Database=key deck", "Username=keydeck_api", "Password=x")]
    [InlineData("Database=keydeck", "Username=key deck", "Password=x")]
    public void MissingOrMalformedCredentialFieldFailsClosed(
        string database,
        string username,
        string password)
    {
        using var secret = Secret(
            $"Host=db.keydeck.example;Port=5432;{database};{username};{password}");

        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());

        Assert.False(result.IsValid);
    }

    [Fact]
    public void InvalidUtf8FailsClosed()
    {
        using var secret = ProtectedConfigurationSecret.Create([0xC3, 0x28]);

        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(31, 20)]
    [InlineData(5, 0)]
    [InlineData(5, 101)]
    public void ForgedOutOfRangeIntentFailsBeforeProviderBuild(int timeout, int pool)
    {
        using var secret = Secret(BasePayload());
        var intent = Intent() with
        {
            CommandTimeoutSeconds = timeout,
            MaximumPoolSize = pool,
        };

        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, intent);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void DisposedSecretFailsClosed()
    {
        var secret = Secret(BasePayload());
        secret.Dispose();

        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task HandleDiagnosticsAreRedactedAndUseAfterDisposeFails()
    {
        using var secret = Secret(BasePayload());
        var result = CommunityPostgreSqlDataSourceFactory.Build(secret, Intent());
        var handle = result.Handle!;

        var text = handle.ToString();
        await handle.DisposeAsync();

        Assert.Contains("DataSource = [REDACTED]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("db.keydeck.example", text, StringComparison.Ordinal);
        Assert.DoesNotContain("not-a-real-secret", text, StringComparison.Ordinal);
        Assert.True(handle.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => handle.CreateDbContextOptions());
    }

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.UTF8.GetBytes(value));

    private static string BasePayload(string host = "db.keydeck.example") =>
        $"Host={host};Port=5432;Database=keydeck;Username=keydeck_api;Password=not-a-real-secret";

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
