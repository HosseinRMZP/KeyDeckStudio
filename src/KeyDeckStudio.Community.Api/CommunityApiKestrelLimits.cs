using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace KeyDeckStudio.Community.Api;

/// <summary>Applies conservative transport limits for the health-only executable.</summary>
public static class CommunityApiKestrelLimits
{
    /// <summary>Maximum accepted request-header count.</summary>
    public const int MaximumRequestHeaderCount = 32;

    /// <summary>Maximum aggregate request-header bytes.</summary>
    public const int MaximumRequestHeaderBytes = 16 * 1024;

    /// <summary>Maximum request-line bytes.</summary>
    public const int MaximumRequestLineBytes = 8 * 1024;

    /// <summary>Maximum time allowed to receive request headers.</summary>
    public static readonly TimeSpan RequestHeadersTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Maximum idle keep-alive duration.</summary>
    public static readonly TimeSpan KeepAliveTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Applies the fixed limits without reading configuration.</summary>
    /// <param name="options">The Kestrel server options.</param>
    public static void Apply(KestrelServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.AddServerHeader = false;
        options.AllowSynchronousIO = false;
        options.Limits.MaxRequestBodySize = 0;
        options.Limits.MaxRequestHeaderCount = MaximumRequestHeaderCount;
        options.Limits.MaxRequestHeadersTotalSize = MaximumRequestHeaderBytes;
        options.Limits.MaxRequestLineSize = MaximumRequestLineBytes;
        options.Limits.RequestHeadersTimeout = RequestHeadersTimeout;
        options.Limits.KeepAliveTimeout = KeepAliveTimeout;
        options.Limits.MaxConcurrentConnections = 128;
        options.Limits.MaxConcurrentUpgradedConnections = 0;
    }
}
