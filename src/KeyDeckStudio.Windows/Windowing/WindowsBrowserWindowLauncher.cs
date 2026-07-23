using System.Diagnostics;
using System.IO;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.Windowing;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Windows.Windowing;

/// <summary>
/// Resolves and starts one supported browser with separately represented new-window
/// arguments. This adapter is unregistered and disabled in production.
/// </summary>
public sealed class WindowsBrowserWindowLauncher : IBrowserWindowLauncher
{
    private static readonly HashSet<string> SupportedBrowserExecutables =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "chrome.exe",
            "msedge.exe",
            "firefox.exe",
        };

    private readonly IAutomationResourceResolver resourceResolver;
    private readonly IWindowsBrowserProcessStarter processStarter;
    private readonly IWindowsExecutableFileProbe fileProbe;
    private readonly bool isEnabled;

    /// <summary>Initializes the production-disabled adapter.</summary>
    public WindowsBrowserWindowLauncher(IAutomationResourceResolver resourceResolver)
        : this(
            resourceResolver,
            new WindowsBrowserProcessStarter(),
            new WindowsExecutableFileProbe(),
            FutureFeatureDefaults.Values[FutureProductFeature.MultiMonitorAutomation])
    {
    }

    internal WindowsBrowserWindowLauncher(
        IAutomationResourceResolver resourceResolver,
        IWindowsBrowserProcessStarter processStarter,
        IWindowsExecutableFileProbe fileProbe,
        bool isEnabled)
    {
        this.resourceResolver = resourceResolver ??
            throw new ArgumentNullException(nameof(resourceResolver));
        this.processStarter = processStarter ??
            throw new ArgumentNullException(nameof(processStarter));
        this.fileProbe = fileProbe ?? throw new ArgumentNullException(nameof(fileProbe));
        this.isEnabled = isEnabled;
    }

    /// <inheritdoc />
    public async Task<BrowserWindowLaunchResult> LaunchAsync(
        BrowserWindowLaunchRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!isEnabled)
        {
            return BrowserWindowLaunchResult.Failed(BrowserWindowLaunchStatus.Disabled);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return BrowserWindowLaunchResult.Failed(BrowserWindowLaunchStatus.Cancelled);
        }

        AutomationResourceResolution resolution;
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromMilliseconds(request.TimeoutMilliseconds));
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeout.Token);
        try
        {
            resolution = await resourceResolver.ResolveAsync(
                request.ApplicationReferenceId,
                AutomationResourceKind.Application,
                budget.Token).WaitAsync(budget.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return BrowserWindowLaunchResult.Failed(
                cancellationToken.IsCancellationRequested
                    ? BrowserWindowLaunchStatus.Cancelled
                    : BrowserWindowLaunchStatus.TimedOut);
        }

        if (resolution is not
            {
                Status: AutomationResourceResolutionStatus.Resolved,
                Kind: AutomationResourceKind.Application,
                LocalPath: not null,
            } ||
            !ApprovedExecutablePolicy.TryNormalize(resolution.LocalPath, out var executablePath) ||
            !fileProbe.Exists(executablePath) ||
            !SupportedBrowserExecutables.Contains(Path.GetFileName(executablePath)))
        {
            return BrowserWindowLaunchResult.Failed(
                BrowserWindowLaunchStatus.ApplicationNotFound);
        }

        if (budget.IsCancellationRequested)
        {
            return BrowserWindowLaunchResult.Failed(
                cancellationToken.IsCancellationRequested
                    ? BrowserWindowLaunchStatus.Cancelled
                    : BrowserWindowLaunchStatus.TimedOut);
        }

        var started = processStarter.Start(
            executablePath,
            ["--new-window", request.Destination],
            request.LaunchOperationId);
        return started.Status switch
        {
            WindowsBrowserProcessStartStatus.Started
                when started.Process is not null &&
                     started.Process.LaunchOperationId == request.LaunchOperationId =>
                BrowserWindowLaunchResult.Launched(started.Process),
            WindowsBrowserProcessStartStatus.Started =>
                BrowserWindowLaunchResult.Failed(BrowserWindowLaunchStatus.IdentityUnavailable),
            WindowsBrowserProcessStartStatus.IdentityUnavailable =>
                BrowserWindowLaunchResult.Failed(BrowserWindowLaunchStatus.IdentityUnavailable),
            _ => BrowserWindowLaunchResult.Failed(BrowserWindowLaunchStatus.StartFailed),
        };
    }
}

internal enum WindowsBrowserProcessStartStatus
{
    Started = 0,
    StartFailed = 1,
    IdentityUnavailable = 2,
}

internal sealed record WindowsBrowserProcessStartResult(
    WindowsBrowserProcessStartStatus Status,
    LaunchedProcessIdentity? Process = null);

internal interface IWindowsBrowserProcessStarter
{
    WindowsBrowserProcessStartResult Start(
        string executablePath,
        IReadOnlyList<string> arguments,
        Guid launchOperationId);
}

internal interface IWindowsExecutableFileProbe
{
    bool Exists(string executablePath);
}

internal sealed class WindowsExecutableFileProbe : IWindowsExecutableFileProbe
{
    public bool Exists(string executablePath) => File.Exists(executablePath);
}

internal sealed class WindowsBrowserProcessStarter : IWindowsBrowserProcessStarter
{
    public WindowsBrowserProcessStartResult Start(
        string executablePath,
        IReadOnlyList<string> arguments,
        Guid launchOperationId)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return new WindowsBrowserProcessStartResult(
                    WindowsBrowserProcessStartStatus.StartFailed);
            }

            try
            {
                return new WindowsBrowserProcessStartResult(
                    WindowsBrowserProcessStartStatus.Started,
                    new LaunchedProcessIdentity(
                        launchOperationId,
                        process.Id,
                        new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero)));
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return new WindowsBrowserProcessStartResult(
                    WindowsBrowserProcessStartStatus.IdentityUnavailable);
            }
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new WindowsBrowserProcessStartResult(
                WindowsBrowserProcessStartStatus.StartFailed);
        }
    }
}
