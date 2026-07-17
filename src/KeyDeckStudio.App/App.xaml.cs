using System.Diagnostics.CodeAnalysis;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KeyDeckStudio.App;

[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "WPF owns the Application lifetime; OnExit deterministically disposes the Host and Mutex.")]
public partial class App : System.Windows.Application
{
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
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();
        host = builder.Build();
        await host.StartAsync();

        mainViewModel = host.Services.GetRequiredService<MainViewModel>();
        var window = host.Services.GetRequiredService<MainWindow>();
        window.DataContext = mainViewModel;
        MainWindow = window;
        window.Show();
        await mainViewModel.InitializeAsync();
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
