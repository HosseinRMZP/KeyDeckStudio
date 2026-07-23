using KeyDeckStudio.Core.Displays;
using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Windowing;

/// <summary>Applies one freshly validated exact monitor placement.</summary>
public interface IWindowPlacementExecutor
{
    /// <summary>Validates fresh topology and applies at most one native placement.</summary>
    /// <param name="request">The reviewed exact placement intent.</param>
    /// <param name="currentSnapshot">A fresh current-session monitor snapshot.</param>
    /// <param name="cancellationToken">Cancels before native movement starts.</param>
    /// <returns>A closed result without platform error details.</returns>
    Task<WindowPlacementExecutionResult> PlaceAsync(
        WindowPlacementRequest request,
        DisplayMonitorSnapshot currentSnapshot,
        CancellationToken cancellationToken);
}
