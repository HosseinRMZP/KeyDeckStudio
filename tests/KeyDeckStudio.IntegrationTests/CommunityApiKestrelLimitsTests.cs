using KeyDeckStudio.Community.Api;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiKestrelLimitsTests
{
    [Fact]
    public void ApplySetsExactHealthOnlyTransportLimits()
    {
        var options = new KestrelServerOptions();

        CommunityApiKestrelLimits.Apply(options);

        Assert.False(options.AddServerHeader);
        Assert.False(options.AllowSynchronousIO);
        Assert.Equal(0, options.Limits.MaxRequestBodySize);
        Assert.Equal(32, options.Limits.MaxRequestHeaderCount);
        Assert.Equal(16 * 1024, options.Limits.MaxRequestHeadersTotalSize);
        Assert.Equal(8 * 1024, options.Limits.MaxRequestLineSize);
        Assert.Equal(TimeSpan.FromSeconds(5), options.Limits.RequestHeadersTimeout);
        Assert.Equal(TimeSpan.FromSeconds(30), options.Limits.KeepAliveTimeout);
        Assert.Equal(128, options.Limits.MaxConcurrentConnections);
        Assert.Equal(0, options.Limits.MaxConcurrentUpgradedConnections);
    }
}
