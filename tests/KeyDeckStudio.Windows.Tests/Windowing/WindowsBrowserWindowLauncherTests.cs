using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Windowing;
using KeyDeckStudio.Windows.Windowing;

namespace KeyDeckStudio.Windows.Tests.Windowing;

public sealed class WindowsBrowserWindowLauncherTests
{
    [Fact]
    public async Task ProductionConstructorIsDisabledBeforeResolution()
    {
        var resolver = new FakeResolver();
        var launcher = new WindowsBrowserWindowLauncher(resolver);

        var result = await launcher.LaunchAsync(Request(), CancellationToken.None);

        Assert.Equal(BrowserWindowLaunchStatus.Disabled, result.Status);
        Assert.Equal(0, resolver.Calls);
    }

    [Theory]
    [InlineData(@"C:\Browsers\chrome.exe")]
    [InlineData(@"C:\Browsers\msedge.exe")]
    [InlineData(@"C:\Browsers\firefox.exe")]
    public async Task SupportedBrowserUsesSeparateNewWindowArguments(string path)
    {
        var resolver = new FakeResolver { Path = path };
        var starter = new FakeStarter();
        var launcher = Enabled(resolver, starter);

        var result = await launcher.LaunchAsync(Request(), CancellationToken.None);

        Assert.Equal(BrowserWindowLaunchStatus.Launched, result.Status);
        Assert.Equal(path, starter.ExecutablePath);
        Assert.Equal(["--new-window", "https://example.com/"], starter.Arguments);
        Assert.NotNull(result.Process);
    }

    [Fact]
    public async Task UnsupportedExecutableNeverStarts()
    {
        var resolver = new FakeResolver { Path = @"C:\Apps\notepad.exe" };
        var starter = new FakeStarter();

        var result = await Enabled(resolver, starter)
            .LaunchAsync(Request(), CancellationToken.None);

        Assert.Equal(BrowserWindowLaunchStatus.ApplicationNotFound, result.Status);
        Assert.Equal(0, starter.Calls);
    }

    [Theory]
    [InlineData(AutomationResourceResolutionStatus.NotFound)]
    [InlineData(AutomationResourceResolutionStatus.Stale)]
    [InlineData(AutomationResourceResolutionStatus.TypeMismatch)]
    public async Task UnresolvedApplicationNeverStarts(
        AutomationResourceResolutionStatus status)
    {
        var resolver = new FakeResolver { Status = status };
        var starter = new FakeStarter();

        var result = await Enabled(resolver, starter)
            .LaunchAsync(Request(), CancellationToken.None);

        Assert.Equal(BrowserWindowLaunchStatus.ApplicationNotFound, result.Status);
        Assert.Equal(0, starter.Calls);
    }

    [Fact]
    public Task StartFailureRemainsClosed() =>
        AssertProcessFailureAsync(
            WindowsBrowserProcessStartStatus.StartFailed,
            BrowserWindowLaunchStatus.StartFailed);

    [Fact]
    public Task MissingIdentityRemainsClosed() =>
        AssertProcessFailureAsync(
            WindowsBrowserProcessStartStatus.IdentityUnavailable,
            BrowserWindowLaunchStatus.IdentityUnavailable);

    private static async Task AssertProcessFailureAsync(
        WindowsBrowserProcessStartStatus processStatus,
        BrowserWindowLaunchStatus expected)
    {
        var starter = new FakeStarter { Status = processStatus };

        var result = await Enabled(new FakeResolver(), starter)
            .LaunchAsync(Request(), CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.Process);
    }

    [Fact]
    public async Task CancellationStopsBeforeResolution()
    {
        var resolver = new FakeResolver();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await Enabled(resolver, new FakeStarter())
            .LaunchAsync(Request(), cancellation.Token);

        Assert.Equal(BrowserWindowLaunchStatus.Cancelled, result.Status);
        Assert.Equal(0, resolver.Calls);
    }

    [Fact]
    public async Task ResolutionTimeoutDoesNotStartAProcess()
    {
        var resolver = new FakeResolver { NeverCompletes = true };
        var starter = new FakeStarter();

        var result = await Enabled(resolver, starter)
            .LaunchAsync(Request(timeoutMilliseconds: 100), CancellationToken.None);

        Assert.Equal(BrowserWindowLaunchStatus.TimedOut, result.Status);
        Assert.Equal(0, starter.Calls);
    }

    private static WindowsBrowserWindowLauncher Enabled(
        FakeResolver resolver,
        FakeStarter starter) => new(
        resolver,
        starter,
        new ExistingFileProbe(),
        true);

    private static BrowserWindowLaunchRequest Request(
        int timeoutMilliseconds = 5_000) => new(
        Guid.Parse("b2406a8d-558e-4094-a309-2c3acbdc0ff4"),
        Guid.NewGuid(),
        Guid.NewGuid(),
        "browser-resource-1",
        "https://example.com",
        BrowserWindowLaunchMode.NewWindow,
        timeoutMilliseconds);

    private sealed class FakeResolver : IAutomationResourceResolver
    {
        internal int Calls { get; private set; }
        internal string Path { get; set; } = @"C:\Browsers\chrome.exe";
        internal AutomationResourceResolutionStatus Status { get; set; } =
            AutomationResourceResolutionStatus.Resolved;
        internal bool NeverCompletes { get; set; }

        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (NeverCompletes)
            {
                return new TaskCompletionSource<AutomationResourceResolution>(
                    TaskCreationOptions.RunContinuationsAsynchronously).Task;
            }

            return Task.FromResult(new AutomationResourceResolution(
                Status,
                expectedKind,
                Status == AutomationResourceResolutionStatus.Resolved ? Path : null));
        }
    }

    private sealed class FakeStarter : IWindowsBrowserProcessStarter
    {
        internal int Calls { get; private set; }
        internal string? ExecutablePath { get; private set; }
        internal IReadOnlyList<string>? Arguments { get; private set; }
        internal WindowsBrowserProcessStartStatus Status { get; set; } =
            WindowsBrowserProcessStartStatus.Started;

        public WindowsBrowserProcessStartResult Start(
            string executablePath,
            IReadOnlyList<string> arguments,
            Guid launchOperationId)
        {
            Calls++;
            ExecutablePath = executablePath;
            Arguments = arguments.ToArray();
            return Status == WindowsBrowserProcessStartStatus.Started
                ? new WindowsBrowserProcessStartResult(
                    Status,
                    new LaunchedProcessIdentity(
                        launchOperationId,
                        1234,
                        new DateTimeOffset(2026, 7, 24, 0, 30, 0, TimeSpan.Zero)))
                : new WindowsBrowserProcessStartResult(Status);
        }
    }

    private sealed class ExistingFileProbe : IWindowsExecutableFileProbe
    {
        public bool Exists(string executablePath) => true;
    }
}
