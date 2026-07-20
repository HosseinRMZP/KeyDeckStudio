using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed partial class RawInputHostedService(
    RawInputKeyboardSource source,
    IRuntimeStateStore runtimeState,
    AgentDiagnosticsState diagnostics,
    ILogger<RawInputHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        source.DeviceEnumerationFailed += OnDeviceEnumerationFailed;
        source.InputSourceFaulted += OnInputSourceFaulted;
        source.DevicesChanged += OnDevicesChanged;
        try
        {
            await source.StartAsync(cancellationToken).ConfigureAwait(false);
            LogInputRegistered(logger, source.Devices.Count);
        }
        catch (Exception exception)
        {
            source.DeviceEnumerationFailed -= OnDeviceEnumerationFailed;
            source.InputSourceFaulted -= OnInputSourceFaulted;
            source.DevicesChanged -= OnDevicesChanged;
            diagnostics.RecordError("Raw Input registration failed. See the local log for details.");
            LogRegistrationFailed(logger, exception);
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        source.DeviceEnumerationFailed -= OnDeviceEnumerationFailed;
        source.InputSourceFaulted -= OnInputSourceFaulted;
        source.DevicesChanged -= OnDevicesChanged;
        await source.StopAsync().ConfigureAwait(false);
    }

    private void OnDevicesChanged(object? sender, KeyboardDevicesChangedEventArgs eventArgs)
    {
        _ = sender;
        runtimeState.RetainConnectedDevices(eventArgs.Devices.Select(device => device.Id));
    }

    private void OnDeviceEnumerationFailed(object? sender, DeviceEnumerationFailedEventArgs eventArgs)
    {
        _ = sender;
        diagnostics.RecordError("Keyboard enumeration failed. Existing device information remains available.");
        LogEnumerationFailed(logger, eventArgs.Exception);
    }

    private void OnInputSourceFaulted(object? sender, InputSourceFaultedEventArgs eventArgs)
    {
        _ = sender;
        diagnostics.RecordError("Raw Input stopped unexpectedly. Restart the Agent and review the local log.");
        LogInputLoopFailed(logger, eventArgs.Exception);
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Raw Input registered with {DeviceCount} keyboard device(s).")]
    private static partial void LogInputRegistered(ILogger logger, int deviceCount);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "Raw Input registration failed.")]
    private static partial void LogRegistrationFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Keyboard enumeration failed.")]
    private static partial void LogEnumerationFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Error, Message = "The Raw Input message loop stopped unexpectedly.")]
    private static partial void LogInputLoopFailed(ILogger logger, Exception exception);
}
