using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Creates distinct unregistered handlers for the two transports whose
/// destinations remain fixed by their transport implementations.
/// </summary>
internal sealed class CommunityGoogleFixedEndpointHandlerFactory :
    ICommunityGoogleAuthenticatedRuntimeHandlerFactory
{
    internal static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan PooledConnectionLifetime =
        TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan PooledConnectionIdleTimeout =
        TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan ResponseDrainTimeout =
        TimeSpan.FromSeconds(2);
    internal const int MaximumConnectionsPerServer = 16;
    internal const int MaximumResponseHeadersLengthKilobytes = 16;
    internal const int MaximumResponseDrainBytes = 64 * 1024;

    public ValueTask<HttpMessageHandler> CreateTokenEndpointHandlerAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<HttpMessageHandler>(
            ApplyPolicy(
                CommunityGoogleHttpsTokenEndpointTransport.CreateHardenedHandler(
                    ConnectTimeout)));
    }

    public ValueTask<HttpMessageHandler> CreateJwksHandlerAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<HttpMessageHandler>(
            ApplyPolicy(
                CommunityGoogleHttpsJwksSource.CreateHardenedHandler(
                    ConnectTimeout)));
    }

    private static SocketsHttpHandler ApplyPolicy(SocketsHttpHandler handler)
    {
        handler.AllowAutoRedirect = false;
        handler.AutomaticDecompression = DecompressionMethods.None;
        handler.ConnectTimeout = ConnectTimeout;
        handler.Credentials = null;
        handler.PreAuthenticate = false;
        handler.UseCookies = false;
        handler.UseProxy = false;
        handler.Proxy = null;
        handler.MaxConnectionsPerServer = MaximumConnectionsPerServer;
        handler.MaxResponseHeadersLength =
            MaximumResponseHeadersLengthKilobytes;
        handler.MaxResponseDrainSize = MaximumResponseDrainBytes;
        handler.PooledConnectionLifetime = PooledConnectionLifetime;
        handler.PooledConnectionIdleTimeout = PooledConnectionIdleTimeout;
        handler.ResponseDrainTimeout = ResponseDrainTimeout;
        handler.EnableMultipleHttp2Connections = false;
        handler.ActivityHeadersPropagator = null;
        handler.SslOptions.EnabledSslProtocols =
            SslProtocols.Tls12 | SslProtocols.Tls13;
        handler.SslOptions.CertificateRevocationCheckMode =
            X509RevocationMode.Online;
        return handler;
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleFixedEndpointHandlerFactory)} {{ " +
        $"Endpoints = [FIXED_BY_TRANSPORT], Proxy = Disabled, " +
        $"Credentials = Disabled, TLS = [BOUNDED] }}";
}
