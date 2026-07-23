using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KeyDeckStudio.Infrastructure;

/// <summary>Registers local persistence services.</summary>
public static class DependencyInjection
{
    /// <summary>Adds Phase 1 SQLite persistence.</summary>
    public static IServiceCollection AddKeyDeckInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<DataPathResolver>();
        services.AddSingleton<IDbContextFactory<KeyDeckDbContext>, KeyDeckDbContextFactory>();
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<IAppSettingsStore, AppSettingsStore>();
        services.AddSingleton<IDeviceSettingsStore, DeviceSettingsStore>();
        services.AddSingleton<IBindingRepository, BindingRepository>();
        services.AddSingleton<IAutomationProfileRepository, AutomationProfileRepository>();
        services.AddSingleton<IKeyboardLayoutRepository, JsonKeyboardLayoutRepository>();
        return services;
    }
}
