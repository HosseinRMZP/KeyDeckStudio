using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiProcessTests
{
    [Fact(Timeout = 30_000)]
    public async Task DisabledHostExposesOnlyGenericHealthState()
    {
        var assembly = LocateCommunityApiAssembly();
        var dotnetHost = LocateRepositoryDotNetHost();
        Assert.True(File.Exists(assembly), $"Community API assembly not found at {assembly}");
        Assert.True(File.Exists(dotnetHost), $"Repository .NET host not found at {dotnetHost}");

        var (port, ignoredUrlPort) = ReserveLoopbackPorts();
        var startInfo = new ProcessStartInfo
        {
            FileName = dotnetHost,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(assembly)!,
            Environment =
            {
                ["ASPNETCORE_URLS"] = $"http://0.0.0.0:{ignoredUrlPort}",
                ["KeyDeckStudio__CommunityApi__Version"] = "1",
                ["KeyDeckStudio__CommunityApi__ListenPort"] =
                    port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Logging__LogLevel__Default"] = "Warning",
            },
        };
        startInfo.ArgumentList.Add(assembly);
        using var process = Process.Start(startInfo);
        Assert.NotNull(process);

        try
        {
            using var client = new HttpClient
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}", UriKind.Absolute),
                Timeout = TimeSpan.FromSeconds(2),
            };

            using var live = await GetWhenAvailableAsync(client, "/health/live");
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
            Assert.Equal(
                """{"status":"live"}""",
                await live.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            AssertHardenedHeaders(live);

            using var ready = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
            Assert.Equal(
                """{"status":"unavailable"}""",
                await ready.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            AssertHardenedHeaders(ready);

            using var capabilities = await client.GetAsync(
                "/v1/capabilities",
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, capabilities.StatusCode);
            Assert.Equal(
                """
                {"version":1,"accountsEnabled":false,"googleSignInEnabled":false,"emailSignInEnabled":false,"creatorProfilesEnabled":false}
                """,
                await capabilities.Content.ReadAsStringAsync(
                    TestContext.Current.CancellationToken));
            AssertHardenedHeaders(capabilities);

            using var accountRoute = await client.GetAsync(
                "/v1/auth/start",
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, accountRoute.StatusCode);
            Assert.Equal(
                """{"status":"not_found"}""",
                await accountRoute.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            AssertHardenedHeaders(accountRoute);

            using var post = await client.PostAsync(
                "/health/live",
                content: null,
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
            Assert.Empty(post.Content.Headers.Allow);
            Assert.Equal(
                """{"status":"not_found"}""",
                await post.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            AssertHardenedHeaders(post);

            using var headRequest = new HttpRequestMessage(HttpMethod.Head, "/health/live");
            using var head = await client.SendAsync(
                headRequest,
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
            Assert.Empty(head.Content.Headers.Allow);
            Assert.Equal(0, head.Content.Headers.ContentLength);
            Assert.Empty(
                await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            AssertHardenedHeaders(head);

            using var body = new StringContent("x");
            using var bodyRequest = new HttpRequestMessage(HttpMethod.Get, "/health/live")
            {
                Content = body,
            };
            using var bodyResponse = await client.SendAsync(
                bodyRequest,
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, bodyResponse.StatusCode);
            Assert.Equal(
                """{"status":"not_found"}""",
                await bodyResponse.Content.ReadAsStringAsync(
                    TestContext.Current.CancellationToken));
            AssertHardenedHeaders(bodyResponse);

            Assert.False(await CanConnectAsync(
                ignoredUrlPort,
                TestContext.Current.CancellationToken));
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
        }
    }

    private static async Task<HttpResponseMessage> GetWhenAvailableAsync(HttpClient client, string path)
    {
        Exception? lastFailure = null;
        for (var attempt = 0; attempt < 40; attempt++)
        {
            try
            {
                return await client.GetAsync(path, TestContext.Current.CancellationToken);
            }
            catch (HttpRequestException exception)
            {
                lastFailure = exception;
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }
        }

        throw new TimeoutException("Community API did not become available.", lastFailure);
    }

    private static (int First, int Second) ReserveLoopbackPorts()
    {
        using var first = new TcpListener(IPAddress.Loopback, 0);
        using var second = new TcpListener(IPAddress.Loopback, 0);
        first.Start();
        second.Start();
        return (
            ((IPEndPoint)first.LocalEndpoint).Port,
            ((IPEndPoint)second.LocalEndpoint).Port);
    }

    private static async Task<bool> CanConnectAsync(
        int port,
        CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMilliseconds(500));
        try
        {
            await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static void AssertHardenedHeaders(HttpResponseMessage response)
    {
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Contains("no-cache", response.Headers.Pragma.Select(value => value.Name));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal(
            "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'",
            Header(response, "Content-Security-Policy"));
        Assert.Equal(
            "camera=(), microphone=(), geolocation=()",
            Header(response, "Permissions-Policy"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Resource-Policy"));
        Assert.False(response.Headers.Contains("Server"));
    }

    private static string Header(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues(name, out var values));
        return Assert.Single(values);
    }

    private static string LocateCommunityApiAssembly()
    {
        var targetDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var configurationDirectory = targetDirectory.Parent!;
        var platformDirectory = configurationDirectory.Parent!;
        var projectDirectory = platformDirectory.Parent!;
        var binDirectory = projectDirectory.Parent!;
        return Path.Combine(
            binDirectory.FullName,
            "KeyDeckStudio.Community.Api",
            platformDirectory.Name,
            configurationDirectory.Name,
            "net10.0",
            "KeyDeckStudio.Community.Api.dll");
    }

    private static string LocateRepositoryDotNetHost()
    {
        var targetDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var configurationDirectory = targetDirectory.Parent!;
        var platformDirectory = configurationDirectory.Parent!;
        var projectDirectory = platformDirectory.Parent!;
        var binDirectory = projectDirectory.Parent!;
        return Path.Combine(binDirectory.Parent!.FullName, "dotnet", "dotnet.exe");
    }
}
