using KeyDeckStudio.Community.Api;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiListenerConfigurationTests
{
    [Fact]
    public void MissingSectionUsesLoopbackDefaultPort()
    {
        var result = CommunityApiListenerConfigurationLoader.Load(new ConfigurationManager());

        Assert.True(result.IsValid);
        Assert.Equal(5080, result.Port);
    }

    [Theory]
    [InlineData("1024", 1024)]
    [InlineData("5080", 5080)]
    [InlineData("65535", 65535)]
    public void ExactBoundedPortIsAccepted(string value, int expected)
    {
        var result = CommunityApiListenerConfigurationLoader.Load(
            Configuration(("Version", "1"), ("ListenPort", value)));

        Assert.True(result.IsValid);
        Assert.Equal(expected, result.Port);
    }

    [Theory]
    [InlineData("Version", "2")]
    [InlineData("ListenPort", "1023")]
    [InlineData("ListenPort", "65536")]
    [InlineData("ListenPort", " 5080")]
    [InlineData("ListenPort", "+5080")]
    [InlineData("ListenPort", "not-a-port")]
    [InlineData("ListenAddress", "0.0.0.0")]
    [InlineData("Url", "http://0.0.0.0:5080")]
    public void MalformedOrAddressSettingFailsClosed(string key, string value)
    {
        var configuration = Configuration(("Version", "1"), (key, value));

        var result = CommunityApiListenerConfigurationLoader.Load(configuration);

        Assert.False(result.IsValid);
        Assert.Equal(5080, result.Port);
    }

    [Fact]
    public void ConfiguredSectionRequiresVersion()
    {
        var result = CommunityApiListenerConfigurationLoader.Load(
            Configuration(("ListenPort", "5080")));

        Assert.False(result.IsValid);
    }

    private static ConfigurationManager Configuration(
        params (string Key, string Value)[] values)
    {
        var configuration = new ConfigurationManager();
        foreach (var (key, value) in values)
        {
            configuration[$"KeyDeckStudio:CommunityApi:{key}"] = value;
        }

        return configuration;
    }
}
