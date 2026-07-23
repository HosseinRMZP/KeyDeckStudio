using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityPersistenceIntentConfigurationTests
{
    [Fact]
    public void MissingSectionReturnsValidUnconfiguredPostgreSqlIntent()
    {
        var result = CommunityIdentityPersistenceIntentConfigurationLoader.Load(
            new ConfigurationManager());

        Assert.True(result.IsValid);
        Assert.Equal(CommunityIdentityPersistenceIntentConfiguration.Disabled, result.Configuration);
        Assert.False(result.Configuration.IsConfigured);
    }

    [Fact]
    public void ExactProtectedReferenceAndBoundsAreAcceptedWithoutSecretResolution()
    {
        var result = CommunityIdentityPersistenceIntentConfigurationLoader.Load(
            Configuration(
                ("Version", "1"),
                ("Provider", "PostgreSql"),
                ("ConnectionReferenceKind", "ManagedSecretStore"),
                ("ConnectionReferenceId", "community/postgresql/current"),
                ("CommandTimeoutSeconds", "12"),
                ("MaximumPoolSize", "40")));

        Assert.True(result.IsValid);
        Assert.True(result.Configuration.IsConfigured);
        Assert.Equal(CommunityIdentityPersistenceProvider.PostgreSql, result.Configuration.Provider);
        Assert.Equal(ProtectedConfigurationReferenceKind.ManagedSecretStore, result.Configuration.ConnectionReference!.Kind);
        Assert.Equal("community/postgresql/current", result.Configuration.ConnectionReference.ReferenceId);
        Assert.Equal(12, result.Configuration.CommandTimeoutSeconds);
        Assert.Equal(40, result.Configuration.MaximumPoolSize);
    }

    [Fact]
    public void OptionalBoundsUseConservativeDefaults()
    {
        var result = CommunityIdentityPersistenceIntentConfigurationLoader.Load(
            ValidConfiguration());

        Assert.True(result.IsValid);
        Assert.Equal(5, result.Configuration.CommandTimeoutSeconds);
        Assert.Equal(20, result.Configuration.MaximumPoolSize);
    }

    [Theory]
    [InlineData("Version")]
    [InlineData("Provider")]
    [InlineData("ConnectionReferenceKind")]
    [InlineData("ConnectionReferenceId")]
    public void ConfiguredSectionRequiresEveryIdentityField(string omittedKey)
    {
        var configuration = new ConfigurationManager();
        foreach (var (key, value) in RequiredValues())
        {
            if (!string.Equals(key, omittedKey, StringComparison.Ordinal))
            {
                configuration[$"KeyDeckStudio:IdentityPersistence:{key}"] = value;
            }
        }

        AssertInvalidAndUnconfigured(configuration);
    }

    [Theory]
    [InlineData("ConnectionString", "Host=database;Password=secret")]
    [InlineData("Password", "secret")]
    [InlineData("Host", "database")]
    [InlineData("MigrationsCurrent", "true")]
    [InlineData("RepositoryReady", "true")]
    [InlineData("Unknown", "value")]
    public void SecretRuntimeOrUnknownSettingFailsClosed(string key, string value)
    {
        var configuration = ValidConfiguration();
        configuration[$"KeyDeckStudio:IdentityPersistence:{key}"] = value;

        AssertInvalidAndUnconfigured(configuration);
    }

    [Theory]
    [InlineData("Provider", "postgresql")]
    [InlineData("Provider", "SqlServer")]
    [InlineData("Version", "2")]
    [InlineData("CommandTimeoutSeconds", "0")]
    [InlineData("CommandTimeoutSeconds", "31")]
    [InlineData("CommandTimeoutSeconds", " 5")]
    [InlineData("MaximumPoolSize", "0")]
    [InlineData("MaximumPoolSize", "101")]
    [InlineData("MaximumPoolSize", "+20")]
    public void UnsupportedProviderOrMalformedScalarFailsClosed(string key, string value)
    {
        var configuration = ValidConfiguration();
        configuration[$"KeyDeckStudio:IdentityPersistence:{key}"] = value;

        AssertInvalidAndUnconfigured(configuration);
    }

    [Theory]
    [InlineData("ConnectionReferenceKind", "managedsecretstore")]
    [InlineData("ConnectionReferenceKind", "Unsupported")]
    [InlineData("ConnectionReferenceId", "contains a space")]
    [InlineData("ConnectionReferenceId", "x")]
    public void InvalidProtectedReferenceFailsClosed(string key, string value)
    {
        var configuration = ValidConfiguration();
        configuration[$"KeyDeckStudio:IdentityPersistence:{key}"] = value;

        AssertInvalidAndUnconfigured(configuration);
    }

    [Fact]
    public void DiagnosticProjectionNeverPrintsReferenceId()
    {
        var configuration = CommunityIdentityPersistenceIntentConfigurationLoader.Load(
            ValidConfiguration()).Configuration;

        var text = configuration.ToString();

        Assert.Contains("ConnectionReference = [PRESENT]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("community/postgresql/current", text, StringComparison.Ordinal);
    }

    private static ConfigurationManager ValidConfiguration() =>
        Configuration(RequiredValues());

    private static (string Key, string Value)[] RequiredValues() =>
    [
        ("Version", "1"),
        ("Provider", "PostgreSql"),
        ("ConnectionReferenceKind", "ManagedSecretStore"),
        ("ConnectionReferenceId", "community/postgresql/current"),
    ];

    private static ConfigurationManager Configuration(
        params (string Key, string Value)[] values)
    {
        var configuration = new ConfigurationManager();
        foreach (var (key, value) in values)
        {
            configuration[$"KeyDeckStudio:IdentityPersistence:{key}"] = value;
        }

        return configuration;
    }

    private static void AssertInvalidAndUnconfigured(IConfiguration configuration)
    {
        var result = CommunityIdentityPersistenceIntentConfigurationLoader.Load(configuration);

        Assert.False(result.IsValid);
        Assert.Equal(CommunityIdentityPersistenceIntentConfiguration.Disabled, result.Configuration);
        Assert.False(result.Configuration.IsConfigured);
    }
}
