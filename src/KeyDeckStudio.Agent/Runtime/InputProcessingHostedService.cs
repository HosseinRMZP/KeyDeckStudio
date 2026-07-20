using KeyDeckStudio.Application.Input;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Runtime;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed partial class InputProcessingHostedService(
    AgentInputQueue queue,
    KeyEventProcessor processor,
    AgentDiagnosticsState diagnostics,
    ILogger<InputProcessingHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var keyEvent in queue.Channel.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    var result = await processor.ProcessAsync(keyEvent, stoppingToken).ConfigureAwait(false);
                    if (result.Outcome == KeyEventProcessingOutcome.EmergencyModeChanged)
                    {
                        LogEmergencyModeChanged(logger, result.OperatingMode);
                    }
                    else if (result.Outcome == KeyEventProcessingOutcome.ActionScheduled)
                    {
                        LogBindingScheduled(logger, result.BindingId);
                    }
                    else if (result.Outcome == KeyEventProcessingOutcome.ActionQueueFull)
                    {
                        LogBindingQueueFull(logger, result.BindingId);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    diagnostics.RecordError("An input event could not be processed. See the local log for details.");
                    LogInputProcessingFailed(logger, exception);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal Agent shutdown.
        }
    }

    [LoggerMessage(EventId = 1011, Level = LogLevel.Information, Message = "Emergency shortcut changed the global mode to {Mode}.")]
    private static partial void LogEmergencyModeChanged(ILogger logger, GlobalOperatingMode? mode);

    [LoggerMessage(EventId = 1012, Level = LogLevel.Debug, Message = "Binding {BindingId} was scheduled for background execution.")]
    private static partial void LogBindingScheduled(ILogger logger, Guid? bindingId);

    [LoggerMessage(EventId = 1014, Level = LogLevel.Warning, Message = "Binding {BindingId} was rejected because the action queue is full.")]
    private static partial void LogBindingQueueFull(ILogger logger, Guid? bindingId);

    [LoggerMessage(EventId = 1013, Level = LogLevel.Error, Message = "Input event processing failed.")]
    private static partial void LogInputProcessingFailed(ILogger logger, Exception exception);
}
