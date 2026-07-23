using KeyDeckStudio.Core.Displays;

namespace KeyDeckStudio.Application.Displays;

/// <summary>Captures one bounded current-session monitor snapshot.</summary>
public interface IDisplayMonitorDiscovery
{
    /// <summary>Captures one immutable bounded snapshot.</summary>
    /// <param name="cancellationToken">Cancels platform enumeration.</param>
    /// <returns>The validated current-session monitor snapshot.</returns>
    Task<DisplayMonitorSnapshot> CaptureAsync(CancellationToken cancellationToken);
}
