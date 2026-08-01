using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Runtime;
using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Hosting;

namespace KeyDeckStudio.Agent.Runtime;

/// <summary>
/// Owns the opt-in session-only global override and keeps its immutable key set
/// synchronized with the currently selected device and active-layer bindings.
/// </summary>
internal sealed class GlobalKeyOverrideCoordinator(
    IGlobalKeyOverrideHook hook,
    IRuntimeStateStore runtimeState) : IHostedService
{
    private bool enabled;
    private IReadOnlyList<KeyBinding> bindings = [];

    internal bool IsAvailable => hook.IsAvailable;

    internal bool IsEnabled => enabled && hook.IsAvailable;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        runtimeState.ModeChanged += OnModeChanged;
        hook.Start();
        hook.Configure(enabled: false, []);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        runtimeState.ModeChanged -= OnModeChanged;
        enabled = false;
        hook.Configure(enabled: false, []);
        hook.Dispose();
        return Task.CompletedTask;
    }

    internal bool SetEnabled(bool value)
    {
        if (value && !hook.IsAvailable)
        {
            return false;
        }

        enabled = value && runtimeState.GetSnapshot().Mode == GlobalOperatingMode.Enabled;
        Apply();
        return true;
    }

    internal void Synchronize(IReadOnlyList<KeyBinding> currentBindings)
    {
        ArgumentNullException.ThrowIfNull(currentBindings);
        bindings = currentBindings;
        Apply();
    }

    private void Apply()
    {
        hook.Configure(
            enabled,
            bindings
                .Where(binding => binding.IsEnabled)
                .Select(binding => new GlobalKeyOverrideKey(
                    binding.Trigger.ScanCode,
                    binding.Trigger.IsExtended)));
    }

    private void OnModeChanged(GlobalOperatingMode mode)
    {
        if (mode != GlobalOperatingMode.Enabled)
        {
            enabled = false;
            Apply();
        }
    }
}
