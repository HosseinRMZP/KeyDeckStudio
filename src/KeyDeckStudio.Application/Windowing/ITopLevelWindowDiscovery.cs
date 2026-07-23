using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Windowing;

/// <summary>Finds one eligible top-level window owned by an exact launched process.</summary>
public interface ITopLevelWindowDiscovery
{
    /// <summary>Waits within the request timeout and returns a closed safe selection result.</summary>
    /// <param name="request">The exact process and bounded timeout.</param>
    /// <param name="cancellationToken">Cancels discovery without moving a window.</param>
    /// <returns>The exact single-window selection result.</returns>
    Task<TopLevelWindowSelectionResult> FindSingleAsync(
        TopLevelWindowDiscoveryRequest request,
        CancellationToken cancellationToken);
}
