using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KeyDeckStudio.Community.Api;

/// <summary>A safe non-secret projection of enforced PostgreSQL connection behavior.</summary>
public sealed record CommunityPostgreSqlSecurityOptions(
    bool VerifyServerCertificateAndHost,
    bool CheckCertificateRevocation,
    bool SensitiveParameterLoggingEnabled,
    bool DetailedServerErrorsEnabled,
    bool PoolingEnabled,
    int MaximumPoolSize,
    int ConnectionTimeoutSeconds,
    int CommandTimeoutSeconds,
    int CancellationTimeoutMilliseconds);

/// <summary>Owns one configured but unopened Npgsql data source.</summary>
public sealed class CommunityPostgreSqlDataSourceHandle : IAsyncDisposable
{
    private NpgsqlDataSource? dataSource;

    internal CommunityPostgreSqlDataSourceHandle(
        NpgsqlDataSource dataSource,
        CommunityPostgreSqlSecurityOptions securityOptions)
    {
        this.dataSource = dataSource;
        SecurityOptions = securityOptions;
    }

    /// <summary>Gets the non-secret enforced security projection.</summary>
    public CommunityPostgreSqlSecurityOptions SecurityOptions { get; }

    /// <summary>Gets whether the provider-owned secret state has been released.</summary>
    public bool IsDisposed => Volatile.Read(ref dataSource) is null;

    /// <summary>Creates provider options without opening a database connection.</summary>
    public DbContextOptions<CommunityIdentityDbContext> CreateDbContextOptions()
    {
        var current = Volatile.Read(ref dataSource) ??
            throw new ObjectDisposedException(nameof(CommunityPostgreSqlDataSourceHandle));
        return new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseNpgsql(
                current,
                provider => provider.CommandTimeout(SecurityOptions.CommandTimeoutSeconds))
            .EnableSensitiveDataLogging(false)
            .EnableDetailedErrors(false)
            .Options;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        var owned = Interlocked.Exchange(ref dataSource, null);
        if (owned is not null)
        {
            await owned.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityPostgreSqlDataSourceHandle)} {{ DataSource = [REDACTED], " +
        $"Disposed = {IsDisposed}, SecurityOptions = {SecurityOptions} }}";
}

/// <summary>The closed result of building a configured but unopened PostgreSQL data source.</summary>
public enum CommunityPostgreSqlDataSourceBuildFailure
{
    /// <summary>The data source was built successfully.</summary>
    None = 0,
    /// <summary>The non-secret deployment intent was invalid.</summary>
    InvalidIntent = 1,
    /// <summary>The protected payload was missing, malformed or contained unreviewed settings.</summary>
    InvalidPayload = 2,
    /// <summary>Npgsql rejected the fully overridden provider configuration.</summary>
    ProviderRejected = 3,
}

/// <summary>The closed result of building a configured but unopened PostgreSQL data source.</summary>
/// <param name="IsValid">Whether intent and secret payload passed strict validation.</param>
/// <param name="Failure">A bounded non-sensitive failure category.</param>
/// <param name="Handle">The owned unopened handle, or null on failure.</param>
public sealed record CommunityPostgreSqlDataSourceBuildResult(
    bool IsValid,
    CommunityPostgreSqlDataSourceBuildFailure Failure,
    CommunityPostgreSqlDataSourceHandle? Handle);

/// <summary>Builds one hardened unopened PostgreSQL data source from owned protected bytes.</summary>
public static class CommunityPostgreSqlDataSourceFactory
{
    private const int ConnectionTimeoutSeconds = 5;
    private const int CancellationTimeoutMilliseconds = 1000;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly HashSet<string> AllowedInputKeys = new(
        ["Host", "Port", "Database", "Username", "Password"],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Parses a minimal protected payload, overrides security settings and never opens a connection.
    /// </summary>
    /// <param name="secret">Caller-owned resolved connection payload.</param>
    /// <param name="intent">Strict validated non-secret deployment intent.</param>
    /// <returns>An owned unopened data-source handle, or a closed invalid result.</returns>
    public static CommunityPostgreSqlDataSourceBuildResult Build(
        ProtectedConfigurationSecret secret,
        CommunityIdentityPersistenceIntentConfiguration intent)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(intent);
        if (!IsValidIntent(intent))
        {
            return Invalid(CommunityPostgreSqlDataSourceBuildFailure.InvalidIntent);
        }

        if (secret.IsDisposed)
        {
            return Invalid(CommunityPostgreSqlDataSourceBuildFailure.InvalidPayload);
        }

        var temporaryBytes = new byte[secret.Length];
        NpgsqlConnectionStringBuilder? parsed = null;
        string? decoded = null;
        try
        {
            secret.CopyTo(temporaryBytes);
            decoded = StrictUtf8.GetString(temporaryBytes);
            parsed = new NpgsqlConnectionStringBuilder(decoded);
            if (!HasOnlyAllowedKeys(parsed) ||
                !IsValidHost(parsed.Host) ||
                !IsValidIdentifier(parsed.Database, maximumLength: 63) ||
                !IsValidIdentifier(parsed.Username, maximumLength: 128) ||
                string.IsNullOrEmpty(parsed.Password) ||
                parsed.Password.Length > 512 ||
                parsed.Password.Contains('\0', StringComparison.Ordinal))
            {
                return Invalid(CommunityPostgreSqlDataSourceBuildFailure.InvalidPayload);
            }

            var hardened = new NpgsqlConnectionStringBuilder
            {
                Host = parsed.Host!,
                Port = parsed.Port,
                Database = parsed.Database!,
                Username = parsed.Username!,
                Password = parsed.Password!,
                ApplicationName = "KeyDeckStudio.Community.Api",
                SslMode = SslMode.VerifyFull,
                GssEncryptionMode = GssEncryptionMode.Disable,
                CheckCertificateRevocation = false,
                ChannelBinding = ChannelBinding.Prefer,
                PersistSecurityInfo = false,
                LogParameters = false,
                IncludeErrorDetail = false,
                IncludeFailedBatchedCommand = false,
                Pooling = true,
                MinPoolSize = 0,
                MaxPoolSize = intent.MaximumPoolSize,
                Timeout = ConnectionTimeoutSeconds,
                CommandTimeout = intent.CommandTimeoutSeconds,
                CancellationTimeout = CancellationTimeoutMilliseconds,
                ConnectionIdleLifetime = 60,
                ConnectionPruningInterval = 10,
                ConnectionLifetime = 300,
                KeepAlive = 30,
                MaxAutoPrepare = 0,
                NoResetOnClose = false,
                Enlist = false,
                LoadBalanceHosts = false,
            };
            var dataSource = new NpgsqlDataSourceBuilder(hardened.ConnectionString).Build();
            var projection = new CommunityPostgreSqlSecurityOptions(
                VerifyServerCertificateAndHost: true,
                CheckCertificateRevocation: false,
                SensitiveParameterLoggingEnabled: false,
                DetailedServerErrorsEnabled: false,
                PoolingEnabled: true,
                intent.MaximumPoolSize,
                ConnectionTimeoutSeconds,
                intent.CommandTimeoutSeconds,
                CancellationTimeoutMilliseconds);
            return new CommunityPostgreSqlDataSourceBuildResult(
                true,
                CommunityPostgreSqlDataSourceBuildFailure.None,
                new CommunityPostgreSqlDataSourceHandle(dataSource, projection));
        }
        catch (Exception exception) when (
            exception is ArgumentException or InvalidOperationException)
        {
            return Invalid(CommunityPostgreSqlDataSourceBuildFailure.ProviderRejected);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporaryBytes);
            parsed?.Clear();
            decoded = string.Empty;
        }
    }

    private static bool IsValidIntent(
        CommunityIdentityPersistenceIntentConfiguration intent)
    {
        if (intent.Version != CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion ||
            intent.Provider != CommunityIdentityPersistenceProvider.PostgreSql ||
            intent.ConnectionReference is null ||
            intent.CommandTimeoutSeconds is < 1 or > 30 ||
            intent.MaximumPoolSize is < 1 or > 100)
        {
            return false;
        }

        try
        {
            IdentityStartupGate.Validate(
                IdentityCapabilityConfiguration.Disabled with
                {
                    SigningKeyReference = intent.ConnectionReference,
                });
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool HasOnlyAllowedKeys(NpgsqlConnectionStringBuilder builder) =>
        builder.Keys.Cast<string>().All(AllowedInputKeys.Contains);

    private static bool IsValidHost(string? value) =>
        value is not null &&
        value.Length is >= 3 and <= 253 &&
        !value.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
        !value.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) &&
        Uri.CheckHostName(value) == UriHostNameType.Dns &&
        value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '.');

    private static bool IsValidIdentifier(string? value, int maximumLength) =>
        value is not null &&
        value.Length is >= 1 &&
        value.Length <= maximumLength &&
        value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.');

    private static CommunityPostgreSqlDataSourceBuildResult Invalid(
        CommunityPostgreSqlDataSourceBuildFailure failure) =>
        new(false, failure, null);
}
