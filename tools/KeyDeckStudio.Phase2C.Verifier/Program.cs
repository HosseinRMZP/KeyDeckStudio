using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.Windowing;
using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;
using KeyDeckStudio.Windows.Displays;
using KeyDeckStudio.Windows.Windowing;

namespace KeyDeckStudio.Phase2C.Verifier;

internal static class Program
{
    private const string BrowserReferenceId = "phase2c-reviewed-browser";

    public static async Task<int> Main(string[] args)
    {
        try
        {
            var options = VerificationOptions.Parse(args);
            var browserPath = options.BrowserPath ?? BrowserPathLocator.FindSupportedBrowser();
            if (browserPath is null)
            {
                Console.Error.WriteLine(
                    "No supported Chrome, Edge, or Firefox executable was found.");
                return 2;
            }

            var monitorDiscovery = new WindowsDisplayMonitorDiscovery();
            var reviewedSnapshot = await monitorDiscovery.CaptureAsync(CancellationToken.None);
            if (reviewedSnapshot.Monitors.Count is < 1 or > MultiMonitorBrowserPlan.MaximumStepCount)
            {
                Console.Error.WriteLine(
                    $"Verification requires 1-{MultiMonitorBrowserPlan.MaximumStepCount} active monitors.");
                return 3;
            }

            var plan = BuildPlan(reviewedSnapshot, options.Policy);
            var preview = MultiMonitorBrowserPlanPreviewBuilder.Build(plan, reviewedSnapshot);
            if (preview is not
                {
                    Status: MultiMonitorBrowserPlanPreviewStatus.Ready,
                    Preview: not null,
                })
            {
                Console.Error.WriteLine($"Preview failed closed: {preview.Status}.");
                return 4;
            }

            Console.WriteLine("PHASE 2C REVIEWED PREVIEW");
            Console.WriteLine($"Policy: {preview.Preview.ExecutionPolicy}");
            Console.WriteLine($"Browser: {Path.GetFileName(browserPath)}");
            foreach (var row in preview.Preview.Rows)
            {
                Console.WriteLine(
                    $"{row.Order}. {row.MonitorDisplayName} -> {row.Destination}");
            }

            if (!options.ExecuteReviewedPlan)
            {
                Console.WriteLine("Preview only. No browser or window was changed.");
                return 0;
            }

            Console.WriteLine("Executing the exact previewed plan...");
            var result = await CreateEnabledCoordinator(
                    monitorDiscovery,
                    new ExplicitBrowserResourceResolver(browserPath))
                .ExecuteAsync(
                    CreateExecutionRequest(plan, reviewedSnapshot),
                    CancellationToken.None);
            PrintResult(result);
            return result.Status == MultiMonitorBrowserPlanExecutionStatus.Completed ? 0 : 5;
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine($"Verification input rejected: {exception.Message}");
            return 6;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Verification was cancelled.");
            return 7;
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine("Windows could not complete the bounded verification.");
            return 8;
        }
    }

    private static MultiMonitorBrowserPlan BuildPlan(
        DisplayMonitorSnapshot snapshot,
        MultiMonitorBrowserExecutionPolicy policy)
    {
        var steps = snapshot.Monitors.Select((monitor, index) =>
            new MultiMonitorBrowserStep(
                Guid.NewGuid(),
                new DisplayMonitorTarget(
                    DisplayMonitorTarget.CurrentVersion,
                    monitor.MonitorId,
                    MissingMonitorBehavior.StopPlan),
                $"https://example.com/?keydeck-monitor={index + 1}"));
        return new MultiMonitorBrowserPlan(
            Guid.NewGuid(),
            steps,
            policy,
            snapshot.CapturedAtUtc);
    }

    private static MultiMonitorBrowserPlanExecutionRequest CreateExecutionRequest(
        MultiMonitorBrowserPlan plan,
        DisplayMonitorSnapshot reviewedSnapshot) => new(
        plan,
        reviewedSnapshot,
        BrowserReferenceId,
        plan.Steps.Select(step => new MultiMonitorBrowserStepOperation(
            step.StepId,
            Guid.NewGuid(),
            Guid.NewGuid())),
        launchTimeoutMilliseconds: 5_000,
        windowDiscoveryTimeoutMilliseconds: 10_000,
        WindowPlacementMode.Maximized);

    private static MultiMonitorBrowserPlanCoordinator CreateEnabledCoordinator(
        WindowsDisplayMonitorDiscovery monitorDiscovery,
        IAutomationResourceResolver resolver)
    {
        var windowDiscovery = new WindowsTopLevelWindowDiscovery();
        var browserLauncher = new WindowsBrowserWindowLauncher(
            resolver,
            new WindowsBrowserProcessStarter(),
            new WindowsExecutableFileProbe(),
            isEnabled: true);
        var placement = new WindowsWindowPlacementExecutor(
            windowDiscovery.Registry,
            new WindowsWindowPlacementNative(),
            isEnabled: true);
        var step = new MultiMonitorBrowserStepCoordinator(
            monitorDiscovery,
            browserLauncher,
            windowDiscovery,
            placement,
            isEnabled: true);
        return new MultiMonitorBrowserPlanCoordinator(step, isEnabled: true);
    }

    private static void PrintResult(MultiMonitorBrowserPlanExecutionResult result)
    {
        Console.WriteLine($"Plan result: {result.Status}");
        foreach (var step in result.StepResults)
        {
            Console.WriteLine(
                $"{step.StepId:N}: {step.Result.Status}" +
                FormatDetail(step.Result));
        }
    }

    private static string FormatDetail(MultiMonitorBrowserStepExecutionResult result)
    {
        if (result.BrowserLaunchStatus is not null)
        {
            return $" / launch={result.BrowserLaunchStatus}";
        }

        if (result.WindowSelectionStatus is not null)
        {
            return $" / window={result.WindowSelectionStatus}";
        }

        return result.PlacementStatus is not null
            ? $" / placement={result.PlacementStatus}"
            : string.Empty;
    }

    private sealed class ExplicitBrowserResourceResolver(string browserPath)
        : IAutomationResourceResolver
    {
        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(
                string.Equals(referenceId, BrowserReferenceId, StringComparison.Ordinal) &&
                expectedKind == AutomationResourceKind.Application
                    ? new AutomationResourceResolution(
                        AutomationResourceResolutionStatus.Resolved,
                        AutomationResourceKind.Application,
                        browserPath)
                    : new AutomationResourceResolution(
                        AutomationResourceResolutionStatus.NotFound,
                        expectedKind));
        }
    }
}

internal sealed record VerificationOptions(
    bool ExecuteReviewedPlan,
    MultiMonitorBrowserExecutionPolicy Policy,
    string? BrowserPath)
{
    internal static VerificationOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var execute = false;
        var policy = MultiMonitorBrowserExecutionPolicy.Sequential;
        string? browserPath = null;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--execute-reviewed-plan":
                    execute = true;
                    break;
                case "--parallel":
                    policy = MultiMonitorBrowserExecutionPolicy.Parallel;
                    break;
                case "--browser" when index + 1 < args.Length:
                    browserPath = args[++index];
                    break;
                default:
                    throw new ArgumentException($"Unknown or incomplete argument: {args[index]}.");
            }
        }

        return new VerificationOptions(execute, policy, browserPath);
    }
}

internal static class BrowserPathLocator
{
    internal static string? FindSupportedBrowser()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        var candidates = new[]
        {
            Path.Combine(programFiles, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(localAppData, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(programFilesX86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(programFiles, "Mozilla Firefox", "firefox.exe"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
