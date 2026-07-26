using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityCredentialManagerRealAcceptanceTests
{
    private const string ConnectionEnvironmentVariable =
        "KEYDECKSTUDIO_CREDENTIAL_ACCEPTANCE_CONNECTION";

    [Fact(Explicit = true)]
    public async Task TemporaryCredentialsBootstrapSchemaAndProduceExactEvidence()
    {
        var connection = ReadRestrictedConnection();
        var suffix = Guid.NewGuid().ToString("N");
        var connectionReference = Reference($"acceptance/postgresql/{suffix}");
        var signingReference = Reference($"acceptance/signing/{suffix}");
        var providerReference = Reference($"acceptance/provider/{suffix}");
        var targets = new[]
        {
            Target(connectionReference),
            Target(signingReference),
            Target(providerReference),
        };
        var connectionBytes = Encoding.UTF8.GetBytes(connection.HardenedPayload);
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var signingBytes = signingKey.ExportPkcs8PrivateKey();
        var providerBytes = Encoding.UTF8.GetBytes(
            """
            {"version":1,"provider":"Google","clientId":"1234567890-acceptance.apps.googleusercontent.com","clientSecret":"GOCSPX-acceptance-secret"}
            """);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));

        try
        {
            CredentialWriter.Write(targets[0], connectionBytes);
            CredentialWriter.Write(targets[1], signingBytes);
            CredentialWriter.Write(targets[2], providerBytes);
            var resolver = new WindowsCredentialManagerProtectedReferenceResolver();
            var intent = new CommunityIdentityPersistenceIntentConfiguration(
                CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
                CommunityIdentityPersistenceProvider.PostgreSql,
                connectionReference,
                CommandTimeoutSeconds: 20,
                MaximumPoolSize: 4);

            var bootstrap = await CommunityIdentityRepositoryBootstrap.CreateAsync(
                intent,
                resolver,
                TimeSpan.FromSeconds(5),
                timeout.Token);
            Assert.True(bootstrap.IsValid);
            var composition = Assert.IsType<CommunityIdentityRepositoryComposition>(
                bootstrap.Composition);
            await using (composition)
            {
                Assert.NotNull(composition.Repository);
            }

            using var resolvedConnection =
                await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                    resolver,
                    connectionReference,
                    TimeSpan.FromSeconds(5),
                    timeout.Token);
            Assert.NotNull(resolvedConnection);
            var build = CommunityPostgreSqlDataSourceFactory.Build(
                resolvedConnection,
                intent);
            var handle = Assert.IsType<CommunityPostgreSqlDataSourceHandle>(build.Handle);
            await using (handle)
            {
                var factory = new AcceptanceFactory(handle.CreateDbContextOptions());
                await using (var context = factory.CreateDbContext())
                {
                    await context.Database.MigrateAsync(timeout.Token);
                }

                var source = new CommunityResolvedRuntimeReadinessSource(
                    factory,
                    resolver,
                    TimeProvider.System,
                    TimeSpan.FromSeconds(5),
                    TimeSpan.FromMinutes(1),
                    signingReference,
                    providerReference);
                var evidence = await source.ReadAsync(timeout.Token);

                Assert.True(evidence.RepositoryReady);
                Assert.True(evidence.MigrationsCurrent);
                Assert.Equal(signingReference, evidence.ResolvedSigningKeyReference);
                Assert.Equal(
                    providerReference,
                    evidence.ResolvedProviderRegistrationReference);
            }
        }
        finally
        {
            foreach (var target in targets)
            {
                CredentialWriter.Delete(target);
            }

            CryptographicOperations.ZeroMemory(connectionBytes);
            CryptographicOperations.ZeroMemory(signingBytes);
            CryptographicOperations.ZeroMemory(providerBytes);
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await ResetPublicSchemaAsync(connection.DirectConnectionString, cleanup.Token);
        }

        Assert.All(targets, target => Assert.False(CredentialWriter.Exists(target)));
        await AssertEmptyDatabaseAsync(
            connection.DirectConnectionString,
            timeout.Token);
    }

    private static AcceptanceConnection ReadRestrictedConnection()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "The explicit Credential Manager acceptance connection is unavailable.");
        }

        if (!TryCreateConnectionBuilder(value, out var builder))
        {
            throw new InvalidOperationException(
                "The Credential Manager acceptance connection is malformed.");
        }

        var allowed = new HashSet<string>(
            ["Host", "Port", "Database", "Username", "Password"],
            StringComparer.OrdinalIgnoreCase);
        if (!builder.Keys.Cast<string>().All(allowed.Contains) ||
            string.IsNullOrWhiteSpace(builder.Host) ||
            !builder.Host.EndsWith(".neon.tech", StringComparison.OrdinalIgnoreCase) ||
            Uri.CheckHostName(builder.Host) != UriHostNameType.Dns ||
            string.IsNullOrWhiteSpace(builder.Database) ||
            string.IsNullOrWhiteSpace(builder.Username) ||
            string.IsNullOrEmpty(builder.Password))
        {
            throw new InvalidOperationException(
                "Acceptance must target an exact temporary Neon DNS endpoint.");
        }

        var hardenedPayload = builder.ConnectionString;
        builder.SslMode = SslMode.VerifyFull;
        builder.CheckCertificateRevocation = false;
        builder.Pooling = false;
        builder.Timeout = 10;
        builder.CommandTimeout = 20;
        builder.IncludeErrorDetail = false;
        return new AcceptanceConnection(hardenedPayload, builder.ConnectionString);
    }

    private static bool TryCreateConnectionBuilder(
        string value,
        out NpgsqlConnectionStringBuilder builder)
    {
        builder = new NpgsqlConnectionStringBuilder();
        try
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                (uri.Scheme.Equals("postgresql", StringComparison.OrdinalIgnoreCase) ||
                 uri.Scheme.Equals("postgres", StringComparison.OrdinalIgnoreCase)))
            {
                var separator = uri.UserInfo.IndexOf(':', StringComparison.Ordinal);
                var database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
                if (separator <= 0 ||
                    string.IsNullOrEmpty(database) ||
                    database.Contains('/', StringComparison.Ordinal))
                {
                    return false;
                }

                builder.Host = uri.Host;
                builder.Port = uri.IsDefaultPort ? 5432 : uri.Port;
                builder.Database = database;
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..separator]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(separator + 1)..]);
                return true;
            }

            builder.ConnectionString = value;
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or UriFormatException)
        {
            builder.Clear();
            return false;
        }
    }

    private static ProtectedConfigurationReference Reference(string id) =>
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            id);

    private static string Target(ProtectedConfigurationReference reference) =>
        $"KeyDeckStudio/{reference.ReferenceId}";

    private static async Task ResetPublicSchemaAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "DROP SCHEMA public CASCADE; CREATE SCHEMA public;",
            connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task AssertEmptyDatabaseAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM information_schema.tables
            WHERE table_schema = 'public'
            """,
            connection);
        Assert.Equal(0L, Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture));
    }

    private sealed record AcceptanceConnection(
        string HardenedPayload,
        string DirectConnectionString);

    private sealed class AcceptanceFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private static class CredentialWriter
    {
        private const uint GenericType = 1;
        private const uint SessionPersistence = 1;
        private const int NotFound = 1168;

        public static void Write(string target, byte[] value)
        {
            var pointer = Marshal.AllocHGlobal(value.Length);
            try
            {
                Marshal.Copy(value, 0, pointer, value.Length);
                var credential = new NativeCredential
                {
                    Type = GenericType,
                    TargetName = target,
                    CredentialBlobSize = checked((uint)value.Length),
                    CredentialBlob = pointer,
                    Persist = SessionPersistence,
                    UserName = "KeyDeckStudio acceptance",
                };
                if (!CredWrite(ref credential, 0))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
            }
            finally
            {
                var zeroes = new byte[value.Length];
                Marshal.Copy(zeroes, 0, pointer, zeroes.Length);
                Marshal.FreeHGlobal(pointer);
            }
        }

        public static bool Exists(string target)
        {
            if (!CredRead(target, GenericType, 0, out var pointer))
            {
                return false;
            }

            CredFree(pointer);
            return true;
        }

        public static void Delete(string target)
        {
            if (!CredDelete(target, GenericType, 0) &&
                Marshal.GetLastWin32Error() != NotFound)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CredWrite(ref NativeCredential credential, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CredRead(
            string target,
            uint type,
            uint flags,
            out IntPtr credential);

        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CredDelete(string target, uint type, uint flags);

        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr credential);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NativeCredential
        {
            public uint Flags;
            public uint Type;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string? TargetName;
            public IntPtr Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public IntPtr TargetAlias;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string? UserName;
        }
    }
}
