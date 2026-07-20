using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed partial class ActionExecutionHostedService(
    AgentActionQueue queue,
    IActionLauncher actionLauncher,
    IRuntimeStateStore runtimeState,
    AgentDiagnosticsState diagnostics,
    ILogger<ActionExecutionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var scheduled in queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                var executionCancellation = queue.TryBeginExecution(scheduled, stoppingToken);
                if (executionCancellation is null)
                {
                    continue;
                }

                ActionExecutionResult result;
                try
                {
                    result = await actionLauncher
                        .LaunchAsync(scheduled.Action, executionCancellation.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (executionCancellation.IsCancellationRequested)
                {
                    result = ActionExecutionResult.Canceled("The queued action was canceled.");
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    diagnostics.RecordError("A queued action failed unexpectedly; review the local log.");
                    LogActionExecutionFailed(logger, scheduled.BindingId, exception);
                    result = ActionExecutionResult.Failure(
                        "queued_action_failed",
                        "The queued action failed unexpectedly.");
                }
                finally
                {
                    queue.CompleteExecution(executionCancellation);
                }

                runtimeState.RecordActionResult(result);
                LogActionCompleted(logger, scheduled.BindingId, result.Status);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal Agent shutdown.
        }
    }

    [LoggerMessage(EventId = 1021, Level = LogLevel.Information, Message = "Queued binding {BindingId} completed with status {Status}.")]
    private static partial void LogActionCompleted(ILogger logger, Guid bindingId, ActionExecutionStatus status);

    [LoggerMessage(EventId = 1022, Level = LogLevel.Error, Message = "Queued binding {BindingId} failed unexpectedly.")]
    private static partial void LogActionExecutionFailed(ILogger logger, Guid bindingId, Exception exception);
}
