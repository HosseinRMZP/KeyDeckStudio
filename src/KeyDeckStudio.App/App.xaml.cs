using System.Diagnostics.CodeAnalysis;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;
using KeyDeckStudio.Infrastructure.Media;
using KeyDeckStudio.Infrastructure.Persistence;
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
    private const string AppCloseLifecycleSmokeArgument = "--smoke-verify-app-close-lifecycle";
    private const string ColdStartSmokeArgument = "--smoke-observe-cold-start";
    private const string ModeHandshakeSmokeArgument = "--smoke-verify-mode-handshake";
    private const string CaptureHandshakeSmokeArgument = "--smoke-verify-capture-handshake";
    private const string BindingMutationHandshakeSmokeArgument = "--smoke-verify-binding-mutation-handshake";
    private const string DeviceSettingsHandshakeSmokeArgument = "--smoke-verify-device-settings-handshake";
    private const string ScanIdentifyLifecycleSmokeArgument = "--smoke-verify-scan-identify-lifecycle";
    private const string AgentDisconnectedSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_AGENT_DISCONNECTED_SMOKE_EVENT";
    private const string AgentReconnectedSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_AGENT_RECONNECTED_SMOKE_EVENT";
    private const string AgentReconnectReadySmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_AGENT_RECONNECT_READY_SMOKE_EVENT";
    private const string AppCloseSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT";
    private const string ColdStartUnavailableSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_COLD_START_UNAVAILABLE_SMOKE_EVENT";
    private const string ColdStartRecoveredSmokeEventEnvironmentVariable =
        "KEYDECKSTUDIO_COLD_START_RECOVERED_SMOKE_EVENT";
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
        builder.Services.AddSingleton<DataPathResolver>();
        builder.Services.AddSingleton<KeyDeckDbContextFactory>();
        builder.Services.AddSingleton<ILocalMediaCatalog, FileSystemLocalMediaCatalog>();
        builder.Services.AddSingleton<ILocalVideoCatalog, FileSystemLocalVideoCatalog>();
        builder.Services.AddSingleton<ILocalMediaPlaylistRepository>(
            services => new LocalMediaPlaylistRepository(
                services.GetRequiredService<KeyDeckDbContextFactory>()));
        builder.Services.AddSingleton<MediaLibraryViewModel>(
            services => new MediaLibraryViewModel(
                services.GetRequiredService<ILocalMediaCatalog>(),
                services.GetRequiredService<ILocalVideoCatalog>(),
                services.GetRequiredService<ILocalMediaPlaylistRepository>()));
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>(
            services => new MainWindow(
                services.GetRequiredService<MediaLibraryViewModel>()));
        host = builder.Build();
        await host.StartAsync();

        mainViewModel = host.Services.GetRequiredService<MainViewModel>();
        host.Services.GetRequiredService<MediaLibraryViewModel>()
            .ConfigureControlledMediaAssignment(
                mainViewModel.AssignControlledMediaToSelectedKeyAsync);
        var recordReconnectCheckpoint = ConfigureReconnectSmokeObserver(e.Args, mainViewModel);
        var coldStartSmokeRequested = e.Args.Contains(ColdStartSmokeArgument, StringComparer.Ordinal);
        ConfigureColdStartSmokeObserver(coldStartSmokeRequested, mainViewModel);
        var window = host.Services.GetRequiredService<MainWindow>();
        window.DataContext = mainViewModel;
        MainWindow = window;
        window.Show();
        if (coldStartSmokeRequested)
        {
            ObserveAppCloseSmokeRequest(window);
        }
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
            await mainViewModel.InitializeAsync(allowAgentLaunch: !coldStartSmokeRequested);
            await window.VerifyAccessibilityLayoutForSmokeTestAsync();
            SignalUiSmokeReady();
        }

        if (!accessibilitySmokeRequested)
        {
            await mainViewModel.InitializeAsync(allowAgentLaunch: !coldStartSmokeRequested);
        }

        if (!e.Args.Any(argument =>
                argument.StartsWith("--smoke-", StringComparison.Ordinal)))
        {
            await host.Services.GetRequiredService<MediaLibraryViewModel>()
                .InitializeAsync(CancellationToken.None);
        }

        if (recordReconnectCheckpoint is not null)
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            if (window.KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
            {
                throw new InvalidOperationException("Keyboard Designer content was not created.");
            }

            var checkpoint = await UiSmokeVerifier.PrepareAgentReconnectStateAsync(designerView);
            checkpoint = await UiSmokeVerifier.PrepareDeviceSettingsForReconnectAsync(designerView, checkpoint);
            checkpoint = await UiSmokeVerifier.PrepareBindingForReconnectAsync(designerView, checkpoint);
            checkpoint = await UiSmokeVerifier.PrepareActiveCaptureForReconnectAsync(designerView, checkpoint);
            checkpoint = UiSmokeVerifier.PrepareIdentificationForReconnect(designerView, checkpoint);
            recordReconnectCheckpoint(checkpoint);
            SignalUiSmokeEvent(AgentReconnectReadySmokeEventEnvironmentVariable);
        }

        if (e.Args.Contains(AppCloseLifecycleSmokeArgument, StringComparer.Ordinal))
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            if (window.KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
            {
                throw new InvalidOperationException("Keyboard Designer content was not created.");
            }

            ObserveAppCloseSmokeRequest(window);
            await UiSmokeVerifier.PrepareAppCloseLifecycleAsync(designerView);
            SignalUiSmokeReady();
        }

        if (e.Args.Contains(ModeHandshakeSmokeArgument, StringComparer.Ordinal))
        {
            ObserveAppCloseSmokeRequest(window);
            await UiSmokeVerifier.VerifyModeCommandHandshakeAsync(window);
            SignalUiSmokeReady();
        }

        if (e.Args.Contains(CaptureHandshakeSmokeArgument, StringComparer.Ordinal))
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            if (window.KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
            {
                throw new InvalidOperationException("Keyboard Designer content was not created.");
            }

            ObserveAppCloseSmokeRequest(window);
            await UiSmokeVerifier.VerifyCaptureCommandHandshakeAsync(designerView);
            SignalUiSmokeReady();
        }

        if (e.Args.Contains(BindingMutationHandshakeSmokeArgument, StringComparer.Ordinal))
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            if (window.KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
            {
                throw new InvalidOperationException("Keyboard Designer content was not created.");
            }

            ObserveAppCloseSmokeRequest(window);
            await UiSmokeVerifier.VerifyBindingMutationHandshakeAsync(designerView);
            SignalUiSmokeReady();
        }

        if (e.Args.Contains(DeviceSettingsHandshakeSmokeArgument, StringComparer.Ordinal))
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            if (window.KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
            {
                throw new InvalidOperationException("Keyboard Designer content was not created.");
            }

            ObserveAppCloseSmokeRequest(window);
            await UiSmokeVerifier.VerifyDeviceSettingsMutationHandshakeAsync(designerView);
            SignalUiSmokeReady();
        }

        if (e.Args.Contains(ScanIdentifyLifecycleSmokeArgument, StringComparer.Ordinal))
        {
            await window.OpenKeyboardDesignerForSmokeTestAsync();
            if (window.KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
            {
                throw new InvalidOperationException("Keyboard Designer content was not created.");
            }

            ObserveAppCloseSmokeRequest(window);
            await UiSmokeVerifier.VerifyScanIdentifyLifecycleAsync(designerView);
            SignalUiSmokeReady();
        }
    }

    private static void SignalUiSmokeReady()
    {
        SignalUiSmokeEvent(UiSmokeEventEnvironmentVariable);
    }

    private static Action<UiSmokeVerifier.AgentReconnectCheckpoint>? ConfigureReconnectSmokeObserver(
        string[] arguments,
        MainViewModel viewModel)
    {
        if (!arguments.Contains(ReconnectSmokeArgument, StringComparer.Ordinal))
        {
            return null;
        }

        var isPrepared = false;
        var sawUnavailable = false;
        var checkpoint = default(UiSmokeVerifier.AgentReconnectCheckpoint);
        viewModel.AgentAvailabilityChanged += isAvailable =>
        {
            if (!isPrepared)
            {
                return;
            }

            if (!isAvailable)
            {
                UiSmokeVerifier.VerifyAgentDisconnectedState(viewModel, checkpoint);
                sawUnavailable = true;
                SignalUiSmokeEvent(AgentDisconnectedSmokeEventEnvironmentVariable);
            }
            else if (sawUnavailable)
            {
                UiSmokeVerifier.VerifyAgentReconnectedState(viewModel, checkpoint);
                sawUnavailable = false;
                SignalUiSmokeEvent(AgentReconnectedSmokeEventEnvironmentVariable);
            }
        };

        return value =>
        {
            checkpoint = value;
            isPrepared = true;
        };
    }

    private static void ConfigureColdStartSmokeObserver(bool isRequested, MainViewModel viewModel)
    {
        if (!isRequested)
        {
            return;
        }

        var sawUnavailable = false;
        viewModel.AgentAvailabilityChanged += isAvailable =>
        {
            if (!isAvailable)
            {
                UiSmokeVerifier.VerifyColdStartUnavailableState(viewModel);
                sawUnavailable = true;
                SignalUiSmokeEvent(ColdStartUnavailableSmokeEventEnvironmentVariable);
            }
            else if (sawUnavailable)
            {
                UiSmokeVerifier.VerifyColdStartRecoveredState(viewModel);
                sawUnavailable = false;
                SignalUiSmokeEvent(ColdStartRecoveredSmokeEventEnvironmentVariable);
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

    private static void ObserveAppCloseSmokeRequest(MainWindow window)
    {
        var eventName = Environment.GetEnvironmentVariable(AppCloseSmokeEventEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(eventName) ||
            eventName.Length > 160 ||
            !eventName.StartsWith(UiSmokeEventPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The UI smoke event name for {AppCloseSmokeEventEnvironmentVariable} is missing or invalid.");
        }

        _ = Task.Run(() =>
        {
            try
            {
                using var closeEvent = EventWaitHandle.OpenExisting(eventName);
                closeEvent.WaitOne();
                _ = window.Dispatcher.BeginInvoke((Action)window.Close);
            }
            catch (Exception exception) when (
                exception is WaitHandleCannotBeOpenedException or InvalidOperationException or TaskCanceledException)
            {
                // Smoke infrastructure failure is detected by the bounded process test.
            }
        });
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
