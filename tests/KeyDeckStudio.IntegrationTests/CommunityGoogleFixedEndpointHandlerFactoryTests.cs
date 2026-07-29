using System.Net;
using System.Net.Http;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleFixedEndpointHandlerFactoryTests
{
    [Fact]
    public async Task FactoryCreatesDistinctExactlyHardenedHandlers()
    {
        var factory = new CommunityGoogleFixedEndpointHandlerFactory();

        using var token = Assert.IsType<SocketsHttpHandler>(
            await factory.CreateTokenEndpointHandlerAsync(
                TestContext.Current.CancellationToken));
        using var jwks = Assert.IsType<SocketsHttpHandler>(
            await factory.CreateJwksHandlerAsync(
                TestContext.Current.CancellationToken));

        Assert.NotSame(token, jwks);
        AssertPolicy(token);
        AssertPolicy(jwks);
    }

    [Fact]
    public async Task TokenCreationHonorsPreCancellation()
    {
        var factory = new CommunityGoogleFixedEndpointHandlerFactory();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => factory.CreateTokenEndpointHandlerAsync(
                cancellation.Token).AsTask());
    }

    [Fact]
    public async Task JwksCreationHonorsPreCancellation()
    {
        var factory = new CommunityGoogleFixedEndpointHandlerFactory();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => factory.CreateJwksHandlerAsync(
                cancellation.Token).AsTask());
    }

    [Fact]
    public void DiagnosticsContainNoEndpointOrPlatformDetail()
    {
        Assert.Equal(
            "CommunityGoogleFixedEndpointHandlerFactory { " +
            "Endpoints = [FIXED_BY_TRANSPORT], Proxy = Disabled, " +
            "Credentials = Disabled, TLS = [BOUNDED] }",
            new CommunityGoogleFixedEndpointHandlerFactory().ToString());
    }

    private static void AssertPolicy(SocketsHttpHandler handler)
    {
        Assert.False(handler.AllowAutoRedirect);
        Assert.Equal(
            DecompressionMethods.None,
            handler.AutomaticDecompression);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory.ConnectTimeout,
            handler.ConnectTimeout);
        Assert.Null(handler.Credentials);
        Assert.False(handler.PreAuthenticate);
        Assert.False(handler.UseCookies);
        Assert.False(handler.UseProxy);
        Assert.Null(handler.Proxy);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory
                .MaximumConnectionsPerServer,
            handler.MaxConnectionsPerServer);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory
                .MaximumResponseHeadersLengthKilobytes,
            handler.MaxResponseHeadersLength);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory
                .MaximumResponseDrainBytes,
            handler.MaxResponseDrainSize);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory
                .PooledConnectionLifetime,
            handler.PooledConnectionLifetime);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory
                .PooledConnectionIdleTimeout,
            handler.PooledConnectionIdleTimeout);
        Assert.Equal(
            CommunityGoogleFixedEndpointHandlerFactory.ResponseDrainTimeout,
            handler.ResponseDrainTimeout);
        Assert.False(handler.EnableMultipleHttp2Connections);
        Assert.Null(handler.ActivityHeadersPropagator);
        Assert.Equal(
            SslProtocols.Tls12 | SslProtocols.Tls13,
            handler.SslOptions.EnabledSslProtocols);
        Assert.Equal(
            X509RevocationMode.Online,
            handler.SslOptions.CertificateRevocationCheckMode);
        Assert.Null(
            handler.SslOptions.RemoteCertificateValidationCallback);
        Assert.Null(
            handler.SslOptions.LocalCertificateSelectionCallback);
    }
}
