using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Runtime;

/// <summary>Moves suppressed hook transitions onto the existing bounded action queue.</summary>
internal sealed partial class GlobalKeyOverrideProcessingHostedService(
    IGlobalKeyOverrideHook hook,
    GlobalKeyOverrideCoordinator coordinator,
    AgentActionQueue actionQueue,
    ILogger<GlobalKeyOverrideProcessingHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var keyEvent in hook.Events.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                if (coordinator.TrySchedule(keyEvent, actionQueue))
                {
                    LogActionScheduled(logger, keyEvent.ScanCode, keyEvent.IsExtended);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal Agent shutdown.
        }
    }

    [LoggerMessage(
        EventId = 1015,
        Level = LogLevel.Debug,
        Message = "Global key override scheduled the action for scan code {ScanCode} (extended: {IsExtended}).")]
    private static partial void LogActionScheduled(ILogger logger, ushort scanCode, bool isExtended);
}
