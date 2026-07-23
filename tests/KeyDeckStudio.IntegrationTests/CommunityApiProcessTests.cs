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
        var executable = LocateCommunityApiExecutable();
        Assert.True(File.Exists(executable), $"Community API executable not found at {executable}");

        var port = ReserveLoopbackPort();
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            Environment =
            {
                ["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}",
                ["Logging__LogLevel__Default"] = "Warning",
            },
        });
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
            Assert.Equal("no-store", live.Headers.CacheControl?.ToString());
            Assert.False(live.Headers.Contains("Server"));

            using var ready = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
            Assert.Equal(
                """{"status":"unavailable"}""",
                await ready.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal("no-store", ready.Headers.CacheControl?.ToString());

            using var accountRoute = await client.GetAsync(
                "/v1/auth/start",
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, accountRoute.StatusCode);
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

    private static int ReserveLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string LocateCommunityApiExecutable()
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
            "KeyDeckStudio.Community.Api.exe");
    }
}
