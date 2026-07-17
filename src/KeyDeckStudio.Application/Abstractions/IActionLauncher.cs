using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>
/// Launches a validated application action in the current user session.
/// </summary>
public interface IActionLauncher
{
    /// <summary>
    /// Launches an executable using a non-concatenated argument list.
    /// </summary>
    /// <param name="action">Validated launch definition.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A safe action result suitable for diagnostics.</returns>
    Task<ActionExecutionResult> LaunchAsync(
        LaunchApplicationAction action,
        CancellationToken cancellationToken);
}
