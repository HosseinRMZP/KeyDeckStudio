using System.IO;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Runtime;

/// <summary>Restores the Agent-owned device selection before input processing starts.</summary>
internal sealed partial class SelectedDeviceRestoreHostedService(
    IAppSettingsStore appSettingsStore,
    IRuntimeStateStore runtimeState,
    RawInputKeyboardSource inputSource,
    AgentDiagnosticsState diagnostics,
    ILogger<SelectedDeviceRestoreHostedService> logger) : IHostedService
{
    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var selectedDeviceId = await appSettingsStore
                .GetSelectedDeviceIdAsync(cancellationToken)
                .ConfigureAwait(false);
            if (selectedDeviceId is not null)
            {
                inputSource.PreferDeviceIdentity(selectedDeviceId);
                runtimeState.SelectDevice(selectedDeviceId);
            }
        }
        catch (InvalidDataException exception)
        {
            diagnostics.RecordError("The saved keyboard selection was invalid and was ignored.");
            LogInvalidSelection(logger, exception);
        }
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    [LoggerMessage(
        EventId = 1101,
        Level = LogLevel.Error,
        Message = "The persisted selected-device setting was invalid and was ignored.")]
    private static partial void LogInvalidSelection(ILogger logger, Exception exception);
}
