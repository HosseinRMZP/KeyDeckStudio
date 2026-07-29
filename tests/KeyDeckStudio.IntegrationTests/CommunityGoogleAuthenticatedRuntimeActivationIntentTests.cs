using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedRuntimeActivationIntentTests
{
    [Fact]
    public void AbsentSectionIsValidAndDisabled()
    {
        var result =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                new ConfigurationManager());

        Assert.True(result.IsValid);
        Assert.Equal(
            CommunityGoogleAuthenticatedRuntimeActivationIntent.Disabled,
            result.Intent);
        Assert.False(result.Intent.IsConfigured);
    }

    [Fact]
    public void CompleteIntentTransfersExactReferencesAndBounds()
    {
        var result =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                ValidConfiguration());

        Assert.True(result.IsValid);
        Assert.True(result.Intent.IsConfigured);
        Assert.Equal(
            "1234567890-runtime.apps.googleusercontent.com",
            result.Intent.ExpectedGoogleClientId);
        Assert.Equal(
            new Uri("https://identity.example.test/"),
            result.Intent.AccessTokenIssuer);
        Assert.Equal(
            new Uri("https://api.example.test/"),
            result.Intent.AccessTokenAudience);
        Assert.Equal("signing_key_01", result.Intent.AccessTokenSigningKeyId);
        Assert.Equal(
            "community/google/runtime/registration",
            result.Intent.ProviderRegistrationReference!.ReferenceId);
        Assert.Equal(
            "community/google/runtime/postgresql",
            result.Intent.ConnectionReference!.ReferenceId);
        Assert.Equal(
            "community/google/runtime/signing",
            result.Intent.SigningKeyReference!.ReferenceId);
        Assert.Equal(
            "community/google/runtime/refresh-hash",
            result.Intent.RefreshHashKeyReference!.ReferenceId);
        Assert.Equal(
            TimeSpan.FromMilliseconds(5000),
            result.Intent.RegistrationResolutionTimeout);
        Assert.Equal(
            TimeSpan.FromMilliseconds(100),
            result.Intent.TokenRequestTimeout);
        Assert.Equal(
            TimeSpan.FromMilliseconds(10000),
            result.Intent.JwksRequestTimeout);
        Assert.Equal(
            TimeSpan.FromMilliseconds(1),
            result.Intent.ConnectionResolutionTimeout);
        Assert.Equal(
            TimeSpan.FromMilliseconds(5000),
            result.Intent.KeyResolutionTimeout);
    }

    [Fact]
    public void ConfiguredProjectionRevalidatesPublicRecord()
    {
        var valid =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                ValidConfiguration()).Intent;

        Assert.False((valid with { KeyResolutionTimeout = TimeSpan.Zero })
            .IsConfigured);
        Assert.False((valid with
        {
            RefreshHashKeyReference = valid.SigningKeyReference,
        }).IsConfigured);
        Assert.False((valid with
        {
            AccessTokenIssuer = new Uri("http://identity.example.test/"),
        }).IsConfigured);
    }

    [Theory]
    [MemberData(nameof(RequiredKeys))]
    public void ConfiguredSectionRequiresEveryValue(string omittedKey)
    {
        var configuration = Configuration(
            ValidValues().Where(
                pair => !string.Equals(
                    pair.Key,
                    omittedKey,
                    StringComparison.Ordinal)));

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("Unknown", "value")]
    [InlineData("ClientSecret", "not-a-secret")]
    [InlineData("ConnectionString", "Host=db;Password=secret")]
    [InlineData("RuntimeEnabled", "true")]
    public void UnknownSecretOrRuntimeSettingFailsClosed(string key, string value)
    {
        var configuration = ValidConfiguration();
        configuration[Path(key)] = value;

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("ProviderRegistrationReferenceKind", "managedsecretstore")]
    [InlineData("ConnectionReferenceKind", "Unsupported")]
    [InlineData("SigningKeyReferenceId", "contains a space")]
    [InlineData("RefreshHashKeyReferenceId", "x")]
    public void InvalidReferenceFailsClosed(string key, string value)
    {
        var configuration = ValidConfiguration();
        configuration[Path(key)] = value;

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("ConnectionReferenceKind", "ProviderRegistrationReferenceKind")]
    [InlineData("SigningKeyReferenceKind", "ConnectionReferenceKind")]
    [InlineData("RefreshHashKeyReferenceKind", "SigningKeyReferenceKind")]
    [InlineData("RefreshHashKeyReferenceKind", "ProviderRegistrationReferenceKind")]
    public void DuplicateReferencesFailClosed(string targetPrefix, string sourcePrefix)
    {
        var configuration = ValidConfiguration();
        configuration[Path(targetPrefix)] = configuration[Path(sourcePrefix)];
        configuration[Path(targetPrefix.Replace("Kind", "Id", StringComparison.Ordinal))] =
            configuration[Path(sourcePrefix.Replace("Kind", "Id", StringComparison.Ordinal))];

        AssertInvalidAndDisabled(configuration);
    }

    [Theory]
    [InlineData("Version", "1")]
    [InlineData("Version", "3")]
    [InlineData("ExpectedGoogleClientId", "invalid")]
    [InlineData("AccessTokenIssuer", "http://identity.example.test/")]
    [InlineData("AccessTokenIssuer", "https://identity.example.test/?query=1")]
    [InlineData("AccessTokenAudience", "relative")]
    [InlineData("AccessTokenSigningKeyId", "short")]
    [InlineData("RegistrationResolutionTimeoutMilliseconds", "0")]
    [InlineData("RegistrationResolutionTimeoutMilliseconds", "5001")]
    [InlineData("TokenRequestTimeoutMilliseconds", "99")]
    [InlineData("TokenRequestTimeoutMilliseconds", "10001")]
    [InlineData("JwksRequestTimeoutMilliseconds", " 100")]
    [InlineData("ConnectionResolutionTimeoutMilliseconds", "+1")]
    [InlineData("KeyResolutionTimeoutMilliseconds", "5001")]
    public void MalformedOrOutOfRangeScalarFailsClosed(string key, string value)
    {
        var configuration = ValidConfiguration();
        configuration[Path(key)] = value;

        AssertInvalidAndDisabled(configuration);
    }

    [Fact]
    public void DiagnosticsRedactEveryReferenceAndTimeout()
    {
        var intent =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                ValidConfiguration()).Intent;

        var text = intent.ToString();

        Assert.Contains("References = [REDACTED]", text, StringComparison.Ordinal);
        Assert.Contains("Timeouts = [BOUNDED]", text, StringComparison.Ordinal);
        foreach (var pair in ValidValues().Where(
                     value => value.Key.EndsWith("Id", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain(pair.Value, text, StringComparison.Ordinal);
        }
    }

    public static TheoryData<string> RequiredKeys()
    {
        var data = new TheoryData<string>();
        foreach (var pair in ValidValues())
        {
            data.Add(pair.Key);
        }

        return data;
    }

    private static ConfigurationManager ValidConfiguration() =>
        Configuration(ValidValues());

    private static ConfigurationManager Configuration(
        IEnumerable<KeyValuePair<string, string>> values)
    {
        var configuration = new ConfigurationManager();
        foreach (var pair in values)
        {
            configuration[Path(pair.Key)] = pair.Value;
        }

        return configuration;
    }

    private static KeyValuePair<string, string>[] ValidValues() =>
    [
        Pair("Version", "2"),
        Pair(
            "ExpectedGoogleClientId",
            "1234567890-runtime.apps.googleusercontent.com"),
        Pair("AccessTokenIssuer", "https://identity.example.test/"),
        Pair("AccessTokenAudience", "https://api.example.test/"),
        Pair("AccessTokenSigningKeyId", "signing_key_01"),
        Pair("ProviderRegistrationReferenceKind", "ManagedSecretStore"),
        Pair("ProviderRegistrationReferenceId", "community/google/runtime/registration"),
        Pair("ConnectionReferenceKind", "ManagedSecretStore"),
        Pair("ConnectionReferenceId", "community/google/runtime/postgresql"),
        Pair("SigningKeyReferenceKind", "ManagedSecretStore"),
        Pair("SigningKeyReferenceId", "community/google/runtime/signing"),
        Pair("RefreshHashKeyReferenceKind", "ManagedSecretStore"),
        Pair("RefreshHashKeyReferenceId", "community/google/runtime/refresh-hash"),
        Pair("RegistrationResolutionTimeoutMilliseconds", "5000"),
        Pair("TokenRequestTimeoutMilliseconds", "100"),
        Pair("JwksRequestTimeoutMilliseconds", "10000"),
        Pair("ConnectionResolutionTimeoutMilliseconds", "1"),
        Pair("KeyResolutionTimeoutMilliseconds", "5000"),
    ];

    private static KeyValuePair<string, string> Pair(
        string key,
        string value) =>
        new(key, value);

    private static string Path(string key) =>
        $"KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:{key}";

    private static void AssertInvalidAndDisabled(
        IConfiguration configuration)
    {
        var result =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                configuration);

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityGoogleAuthenticatedRuntimeActivationIntent.Disabled,
            result.Intent);
        Assert.False(result.Intent.IsConfigured);
    }
}
