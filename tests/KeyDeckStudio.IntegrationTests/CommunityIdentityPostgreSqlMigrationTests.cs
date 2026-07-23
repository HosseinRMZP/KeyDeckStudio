using System.Data;
using KeyDeckStudio.Community.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityPostgreSqlMigrationTests
{
    private const string InitialMigrationId = "20260723225422_InitialCommunityIdentity";

    [Fact]
    public void OfflineFactorySelectsNpgsqlWithoutConnectionConfiguration()
    {
        using var context = CreateContext();
        var connection = context.Database.GetDbConnection();

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
        Assert.Empty(connection.ConnectionString);
        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Fact]
    public void ExactlyOneReviewedMigrationIsDiscoverable()
    {
        using var context = CreateContext();

        Assert.Equal([InitialMigrationId], context.Database.GetMigrations());
    }

    [Fact]
    public void GeneratedUpgradeSqlContainsOnlyTheFiveReviewedTables()
    {
        using var context = CreateContext();

        var script = context.GetService<IMigrator>().GenerateScript();

        Assert.Equal(5, Count(script, "CREATE TABLE \"Identity"));
        Assert.Contains(
            "CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"",
            script,
            StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"IdentityUserAccounts\"", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"IdentityExternalIdentities\"", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"IdentityUserSessions\"", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"IdentityRefreshTokens\"", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"IdentityAuthorizationCodes\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("INSERT INTO \"Identity", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GeneratedSqlKeepsPostgreSqlTypesBoundsAndRestrictedDeletion()
    {
        using var context = CreateContext();

        var script = context.GetService<IMigrator>().GenerateScript();

        Assert.Contains("uuid", script, StringComparison.Ordinal);
        Assert.Contains("timestamp with time zone", script, StringComparison.Ordinal);
        Assert.Contains("character varying(2048)", script, StringComparison.Ordinal);
        Assert.Contains("character varying(512)", script, StringComparison.Ordinal);
        Assert.Contains("character varying(256)", script, StringComparison.Ordinal);
        Assert.Contains("character varying(43)", script, StringComparison.Ordinal);
        Assert.Equal(5, Count(script, "ON DELETE RESTRICT"));
    }

    [Fact]
    public void GeneratedSqlKeepsExactUniqueSecurityIndexes()
    {
        using var context = CreateContext();

        var script = context.GetService<IMigrator>().GenerateScript();

        Assert.Contains(
            "CREATE UNIQUE INDEX \"IX_IdentityExternalIdentities_Issuer_Subject\"",
            script,
            StringComparison.Ordinal);
        Assert.Contains(
            "CREATE UNIQUE INDEX \"IX_IdentityRefreshTokens_TokenHash\"",
            script,
            StringComparison.Ordinal);
        Assert.Contains(
            "CREATE UNIQUE INDEX \"IX_IdentityAuthorizationCodes_CodeHash\"",
            script,
            StringComparison.Ordinal);
        Assert.Contains(
            "CREATE UNIQUE INDEX \"IX_IdentityUserSessions_TokenFamilyId\"",
            script,
            StringComparison.Ordinal);
    }

    [Fact]
    public void MigrationSnapshotMatchesCurrentRuntimeModel()
    {
        using var context = CreateContext();
        var snapshot = context.GetService<IMigrationsAssembly>().ModelSnapshot;
        var current = context.GetService<IDesignTimeModel>().Model;
        var initializedSnapshot = context.GetService<IModelRuntimeInitializer>().Initialize(
            snapshot!.Model,
            designTime: true,
            context.GetService<IDiagnosticsLogger<DbLoggerCategory.Model.Validation>>());
        var differences = context.GetService<IMigrationsModelDiffer>().GetDifferences(
            initializedSnapshot.GetRelationalModel(),
            current.GetRelationalModel());

        Assert.Empty(differences);
    }

    [Fact]
    public void GeneratedScriptContainsNoConnectionOrCredentialMaterial()
    {
        using var context = CreateContext();

        var script = context.GetService<IMigrator>().GenerateScript();

        Assert.DoesNotContain("Password", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ConnectionString", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Host=", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Username=", script, StringComparison.OrdinalIgnoreCase);
    }

    private static CommunityIdentityDbContext CreateContext() =>
        new CommunityIdentityDesignTimeDbContextFactory().CreateDbContext([]);

    private static int Count(string value, string fragment)
    {
        var count = 0;
        var offset = 0;
        while ((offset = value.IndexOf(fragment, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += fragment.Length;
        }

        return count;
    }
}
