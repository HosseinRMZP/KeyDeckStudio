using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiIdentityConfigurationLoaderTests
{
    [Fact]
    public void MissingSectionReturnsValidDisabledConfiguration()
    {
        var result = CommunityApiIdentityConfigurationLoader.Load(new ConfigurationManager());

        Assert.True(result.IsValid);
        Assert.Equal(IdentityCapabilityConfiguration.Disabled, result.Configuration);
    }

    [Fact]
    public void ConfiguredSectionWithoutVersionFailsClosed()
    {
        var configuration = CreateConfiguration(("AccountsEnabled", "true"));

        AssertInvalidAndDisabled(configuration);
    }

    [Fact]
    public void ValidSectionMapsOnlyConfiguredIntentAndNeverRuntimeReadiness()
    {
        var configuration = CreateConfiguration(
            ("Version", "1"),
            ("AccountsEnabled", "true"),
            ("TokenIssuanceEnabled", "true"),
            ("ExternalProviderEnabled", "true"),
            ("AuthorizationCallbacksEnabled", "true"),
            ("SigningKeyReferenceKind", "ManagedSecretStore"),
            ("SigningKeyReferenceId", "identity/signing/current"),
            ("ProviderRegistrationReferenceKind", "DeploymentEnvironment"),
            ("ProviderRegistrationReferenceId", "KEYDECK_GOOGLE_REGISTRATION"),
            ("PublicHttpsOrigin", "https://accounts.keydeck.example/"));

        var result = CommunityApiIdentityConfigurationLoader.Load(configuration);
        var readiness = IdentityStartupGate.Evaluate(result.Configuration);

        Assert.True(result.IsValid);
        Assert.True(result.Configuration.AccountsEnabled);
        Assert.True(result.Configuration.TokenIssuanceEnabled);
        Assert.True(result.Configuration.ExternalProviderEnabled);
        Assert.True(result.Configuration.AuthorizationCallbacksEnabled);
        Assert.False(result.Configuration.RepositoryReady);
        Assert.False(result.Configuration.MigrationsCurrent);
        Assert.False(readiness.IsReady);
        Assert.Contains(IdentityStartupBlockedReason.RepositoryNotReady, readiness.BlockedReasons);
        Assert.Contains(IdentityStartupBlockedReason.MigrationsNotCurrent, readiness.BlockedReasons);
    }

    [Theory]
    [InlineData("UnknownSetting", "true")]
    [InlineData("RepositoryReady", "true")]
    [InlineData("MigrationsCurrent", "true")]
    public void UnknownOrRuntimeOwnedSettingFailsClosed(string key, string value)
    {
        var configuration = CreateConfiguration(("Version", "1"), (key, value));

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("Version", "2")]
    [InlineData("AccountsEnabled", "yes")]
    [InlineData("TokenIssuanceEnabled", " true")]
    [InlineData("ExternalProviderEnabled", "1")]
    [InlineData("AuthorizationCallbacksEnabled", "")]
    public void MalformedScalarFailsClosed(string key, string value)
    {
        var configuration = CreateConfiguration(("Version", "1"));
        configuration[$"KeyDeckStudio:Identity:{key}"] = value;

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("SigningKeyReferenceKind", "ManagedSecretStore")]
    [InlineData("SigningKeyReferenceId", "identity/signing/current")]
    [InlineData("ProviderRegistrationReferenceKind", "DeploymentEnvironment")]
    [InlineData("ProviderRegistrationReferenceId", "KEYDECK_GOOGLE_REGISTRATION")]
    public void PartialReferenceFailsClosed(string key, string value)
    {
        var configuration = CreateConfiguration(("Version", "1"), (key, value));

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("SigningKeyReferenceKind", "managedsecretstore")]
    [InlineData("SigningKeyReferenceKind", "Unsupported")]
    [InlineData("SigningKeyReferenceId", "contains a space")]
    public void InvalidSigningReferenceFailsClosed(string key, string value)
    {
        var configuration = CreateConfiguration(
            ("Version", "1"),
            ("SigningKeyReferenceKind", "ManagedSecretStore"),
            ("SigningKeyReferenceId", "identity/signing/current"));
        configuration[$"KeyDeckStudio:Identity:{key}"] = value;

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("http://accounts.keydeck.example/")]
    [InlineData("https://localhost/")]
    [InlineData("https://accounts.keydeck.example/path")]
    [InlineData("not-a-uri")]
    public void InvalidPublicOriginFailsClosed(string value)
    {
        var configuration = CreateConfiguration(
            ("Version", "1"),
            ("PublicHttpsOrigin", value));

        AssertInvalidAndDisabled(configuration);
    }

    private static ConfigurationManager CreateConfiguration(
        params (string Key, string Value)[] values)
    {
        var configuration = new ConfigurationManager();
        foreach (var (key, value) in values)
        {
            configuration[$"KeyDeckStudio:Identity:{key}"] = value;
        }

        return configuration;
    }

    private static void AssertInvalidAndDisabled(IConfiguration configuration)
    {
        var result = CommunityApiIdentityConfigurationLoader.Load(configuration);

        Assert.False(result.IsValid);
        Assert.Equal(IdentityCapabilityConfiguration.Disabled, result.Configuration);
    }
}
