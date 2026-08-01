using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading.Channels;
using KeyDeckStudio.Agent.Automation;
using KeyDeckStudio.Agent.Ipc;
using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Agent.Tray;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.Input;
using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Infrastructure;
using KeyDeckStudio.Infrastructure.Logging;
using KeyDeckStudio.Infrastructure.Persistence;
using KeyDeckStudio.Windows.Input;
using KeyDeckStudio.Windows.Processes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent;

[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "WPF owns the Application lifetime; OnExit deterministically stops the Host and disposes the Mutex.")]
public partial class App : System.Windows.Application
{
    private IHost? host;
    private Mutex? singleInstanceMutex;

    protected override async void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        singleInstanceMutex = new Mutex(
            initiallyOwned: true,
            LocalInstanceNames.ResolveMutexName("Agent"),
            out var isFirstInstance);
        if (!isFirstInstance)
        {
            singleInstanceMutex.Dispose();
            singleInstanceMutex = null;
            Shutdown();
            return;
        }

        try
        {
            host = BuildHost();
            await host.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync(CancellationToken.None);
            host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(
                () => Dispatcher.BeginInvoke((Action)(() => Shutdown())));
            await host.StartAsync();
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(
                $"KeyDeck Studio Agent could not start.\n\n{exception.Message}",
                "KeyDeck Studio Agent",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        if (host is not null)
        {
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            if (host is IAsyncDisposable asyncDisposable)
            {
                asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            else
            {
                host.Dispose();
            }

            host = null;
        }

        if (singleInstanceMutex is not null)
        {
            singleInstanceMutex.ReleaseMutex();
            singleInstanceMutex.Dispose();
        }

        base.OnExit(e);
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter<RollingJsonFileLoggerProvider>(
            "Microsoft.Hosting.Lifetime",
            LogLevel.Warning);
        builder.Services.AddKeyDeckInfrastructure();
        builder.Services.AddSingleton<ILoggerProvider>(services =>
        {
            var pathResolver = services.GetRequiredService<DataPathResolver>();
            return new RollingJsonFileLoggerProvider(
                Path.Combine(pathResolver.GetLogDirectory(), "agent.jsonl"));
        });

        builder.Services.AddSingleton<AgentInputQueue>();
        builder.Services.AddSingleton(services => new RawInputKeyboardSource(
            services.GetRequiredService<AgentInputQueue>().Channel.Writer));
        builder.Services.AddSingleton<AgentDiagnosticsState>();
        builder.Services.AddSingleton<IGlobalKeyOverrideHook, GlobalKeyOverrideHook>();
        builder.Services.AddSingleton<GlobalKeyOverrideCoordinator>();
        builder.Services.AddSingleton(new AgentFeatureOptions(
            FutureFeatureDefaults.Values[FutureProductFeature.LocalAutomationWorkflow]));
        builder.Services.AddSingleton<IRuntimeStateStore, InMemoryRuntimeStateStore>();
        builder.Services.AddSingleton<EmergencyShortcutDetector>();
        builder.Services.AddSingleton<IActionLauncher, ProcessActionLauncher>();
        builder.Services.AddSingleton<AgentActionQueue>();
        builder.Services.AddSingleton<IActionScheduler>(services =>
            services.GetRequiredService<AgentActionQueue>());
        builder.Services.AddSingleton<KeyEventProcessor>();
        builder.Services.AddSingleton<AgentSnapshotFactory>();
        builder.Services.AddSingleton<AgentRequestHandler>();
        builder.Services.AddSingleton<
            IAgentLocalAutomationWorkflowCommandService,
            AgentLocalAutomationWorkflowCommandService>();

        builder.Services.AddHostedService<SelectedDeviceRestoreHostedService>();
        builder.Services.AddHostedService(services =>
            services.GetRequiredService<GlobalKeyOverrideCoordinator>());
        builder.Services.AddHostedService<GlobalKeyOverrideProcessingHostedService>();
        builder.Services.AddHostedService<ActionExecutionHostedService>();
        builder.Services.AddHostedService<InputProcessingHostedService>();
        builder.Services.AddHostedService<RawInputHostedService>();
        builder.Services.AddHostedService<NamedPipeServerHostedService>();
        builder.Services.AddHostedService<TrayIconHostedService>();
        return builder.Build();
    }
}
