using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>
/// Executes a validated binding action in the current user session.
/// </summary>
public interface IActionLauncher
{
    /// <summary>
    /// Executes one typed and reviewed binding action.
    /// </summary>
    /// <param name="action">Validated launch definition.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A safe action result suitable for diagnostics.</returns>
    Task<ActionExecutionResult> LaunchAsync(
        BindingAction action,
        CancellationToken cancellationToken);
}
