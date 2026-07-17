using System.Diagnostics;
using System.Drawing;
using System.IO;
using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Runtime;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Forms = System.Windows.Forms;

namespace KeyDeckStudio.Agent.Tray;

internal sealed partial class TrayIconHostedService(
    IRuntimeStateStore runtimeState,
    AgentDiagnosticsState diagnostics,
    ILogger<TrayIconHostedService> logger) : IHostedService, IDisposable
{
    private Forms.NotifyIcon? notifyIcon;
    private Forms.ToolStripMenuItem? enableItem;
    private Forms.ToolStripMenuItem? pauseItem;
    private Forms.ToolStripMenuItem? disableItem;
    private Forms.ToolStripMenuItem? recentErrorItem;
    private System.Windows.Threading.DispatcherTimer? updateTimer;

    public Task StartAsync(CancellationToken cancellationToken) =>
        System.Windows.Application.Current.Dispatcher.InvokeAsync(Initialize).Task;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            Dispose();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(Dispose).Task;
    }

    public void Dispose()
    {
        updateTimer?.Stop();
        updateTimer = null;
        if (notifyIcon is not null)
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            notifyIcon = null;
        }
    }

    private void Initialize()
    {
        if (notifyIcon is not null)
        {
            return;
        }

        var menu = new Forms.ContextMenuStrip();
        var openItem = new Forms.ToolStripMenuItem("Open KeyDeck Studio");
        openItem.Click += (_, _) => OpenDesktopApp();
        enableItem = CreateModeItem("Enable", GlobalOperatingMode.Enabled);
        pauseItem = CreateModeItem("Pause", GlobalOperatingMode.Paused);
        disableItem = CreateModeItem("Disable", GlobalOperatingMode.Disabled);
        recentErrorItem = new Forms.ToolStripMenuItem("Recent error: none") { Enabled = false };
        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => System.Windows.Application.Current.Shutdown();

        menu.Items.AddRange([
            openItem,
            new Forms.ToolStripSeparator(),
            enableItem,
            pauseItem,
            disableItem,
            new Forms.ToolStripSeparator(),
            recentErrorItem,
            new Forms.ToolStripSeparator(),
            exitItem,
        ]);

        notifyIcon = new Forms.NotifyIcon
        {
            ContextMenuStrip = menu,
            Icon = SystemIcons.Information,
            Text = "KeyDeck Studio — Enabled",
            Visible = true,
        };
        notifyIcon.DoubleClick += (_, _) => OpenDesktopApp();

        updateTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500),
        };
        updateTimer.Tick += (_, _) => UpdateStatus();
        updateTimer.Start();
        UpdateStatus();
    }

    private Forms.ToolStripMenuItem CreateModeItem(string text, GlobalOperatingMode mode)
    {
        var item = new Forms.ToolStripMenuItem(text) { CheckOnClick = false };
        item.Click += (_, _) =>
        {
            runtimeState.SetMode(mode);
            UpdateStatus();
        };
        return item;
    }

    private void UpdateStatus()
    {
        if (notifyIcon is null)
        {
            return;
        }

        var mode = runtimeState.GetSnapshot().Mode;
        enableItem!.Checked = mode == GlobalOperatingMode.Enabled;
        pauseItem!.Checked = mode == GlobalOperatingMode.Paused;
        disableItem!.Checked = mode == GlobalOperatingMode.Disabled;
        notifyIcon.Icon = mode switch
        {
            GlobalOperatingMode.Enabled => SystemIcons.Information,
            GlobalOperatingMode.Paused => SystemIcons.Warning,
            _ => SystemIcons.Error,
        };
        notifyIcon.Text = $"KeyDeck Studio — {mode}";
        recentErrorItem!.Text = diagnostics.RecentError is { } error
            ? $"Recent error: {Truncate(error, 80)}"
            : "Recent error: none";
    }

    private void OpenDesktopApp()
    {
        var executable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        if (executable is null)
        {
            diagnostics.RecordError("The KeyDeck Studio desktop executable was not found.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(executable)!,
            });
        }
        catch (Exception exception) when (
            exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            diagnostics.RecordError("The KeyDeck Studio desktop window could not be opened.");
            LogDesktopOpenFailed(logger, exception);
        }
    }

    private static string? LocateSiblingExecutable(string projectName, string executableName)
    {
        var colocated = Path.Combine(AppContext.BaseDirectory, executableName);
        if (File.Exists(colocated))
        {
            return colocated;
        }

        var targetDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var configurationDirectory = targetDirectory.Parent;
        var platformDirectory = configurationDirectory?.Parent;
        var projectDirectory = platformDirectory?.Parent;
        var binDirectory = projectDirectory?.Parent;
        if (configurationDirectory is null || platformDirectory is null || binDirectory is null)
        {
            return null;
        }

        var developmentPath = Path.Combine(
            binDirectory.FullName,
            projectName,
            platformDirectory.Name,
            configurationDirectory.Name,
            targetDirectory.Name,
            executableName);
        return File.Exists(developmentPath) ? developmentPath : null;
    }

    private static string Truncate(string value, int maximumLength) =>
        value.Length <= maximumLength ? value : value[..maximumLength];

    [LoggerMessage(EventId = 1301, Level = LogLevel.Warning, Message = "The desktop application could not be opened from the tray.")]
    private static partial void LogDesktopOpenFailed(ILogger logger, Exception exception);
}
