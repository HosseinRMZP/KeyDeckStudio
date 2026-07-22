using System.Diagnostics.CodeAnalysis;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KeyDeckStudio.App;

[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "WPF owns the Application lifetime; OnExit deterministically disposes the Host and Mutex.")]
public partial class App : System.Windows.Application
{
    private const string UiSmokeEventEnvironmentVariable = "KEYDECKSTUDIO_UI_SMOKE_EVENT";
    private const string ReconnectSmokeArgument = "--smoke-observe-agent-reconnect";
    private const string AgentDisconnectedSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_AGENT_DISCONNECTED_SMOKE_EVENT";
    private const string AgentReconnectedSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_AGENT_RECONNECTED_SMOKE_EVENT";
    private const string UiSmokeEventPrefix = "Local\\KeyDeckStudio.UiSmoke.";
    private IHost? host;
    private Mutex? singleInstanceMutex;
    private MainViewModel? mainViewModel;

    protected override async void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        singleInstanceMutex = new Mutex(
            initiallyOwned: true,
            LocalInstanceNames.ResolveMutexName("App"),
            out var isFirstInstance);
        if (!isFirstInstance)
        {
            singleInstanceMutex.Dispose();
            singleInstanceMutex = null;
            Shutdown();
            return;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<AgentClient>();
        builder.Services.AddSingleton<AgentProcessLauncher>();
        builder.Services.AddSingleton<IKeyboardLayoutRepository, JsonKeyboardLayoutRepository>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();
        host = builder.Build();
        await host.StartAsync();

        mainViewModel = host.Services.GetRequiredService<MainViewModel>();
        ConfigureReconnectSmokeObserver(e.Args, mainViewModel);
        var window = host.Services.GetRequiredService<MainWindow>();
        window.DataContext = mainViewModel;
        MainWindow = window;
        window.Show();
        if (e.Args.Contains(
                global::KeyDeckStudio.App.MainWindow.KeyboardDesignerSmokeArgument,
                StringComparer.Ordinal))
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            SignalUiSmokeReady();
        }

        var accessibilitySmokeRequested = e.Args.Contains(
                global::KeyDeckStudio.App.MainWindow.AccessibilityLayoutSmokeArgument,
                StringComparer.Ordinal);
        if (accessibilitySmokeRequested)
        {
            await mainViewModel.InitializeAsync();
            await window.VerifyAccessibilityLayoutForSmokeTestAsync();
            SignalUiSmokeReady();
        }

        if (!accessibilitySmokeRequested)
        {
            await mainViewModel.InitializeAsync();
        }
    }

    private static void SignalUiSmokeReady()
    {
        SignalUiSmokeEvent(UiSmokeEventEnvironmentVariable);
    }

    private static void ConfigureReconnectSmokeObserver(string[] arguments, MainViewModel viewModel)
    {
        if (!arguments.Contains(ReconnectSmokeArgument, StringComparer.Ordinal))
        {
            return;
        }

        var sawUnavailable = false;
        viewModel.AgentAvailabilityChanged += isAvailable =>
        {
            if (!isAvailable)
            {
                sawUnavailable = true;
                SignalUiSmokeEvent(AgentDisconnectedSmokeEventEnvironmentVariable);
            }
            else if (sawUnavailable)
            {
                SignalUiSmokeEvent(AgentReconnectedSmokeEventEnvironmentVariable);
            }
        };
    }

    private static void SignalUiSmokeEvent(string environmentVariable)
    {
        var eventName = Environment.GetEnvironmentVariable(environmentVariable);
        if (string.IsNullOrWhiteSpace(eventName) ||
            eventName.Length > 160 ||
            !eventName.StartsWith(UiSmokeEventPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The UI smoke event name for {environmentVariable} is missing or invalid.");
        }

        using var readyEvent = EventWaitHandle.OpenExisting(eventName);
        readyEvent.Set();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        mainViewModel?.Dispose();

        if (host is not null)
        {
            host.StopAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            host.Dispose();
        }

        if (singleInstanceMutex is not null)
        {
            singleInstanceMutex.ReleaseMutex();
            singleInstanceMutex.Dispose();
        }

        base.OnExit(e);
    }

}
