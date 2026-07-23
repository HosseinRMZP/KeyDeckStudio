using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Application.Windowing;

/// <summary>Future disabled boundary for one reviewed browser-window launch.</summary>
public interface IBrowserWindowLauncher
{
    /// <summary>
    /// Resolves the opaque application reference separately from the reviewed destination
    /// and returns only a closed result and exact process receipt.
    /// </summary>
    /// <param name="request">The reviewed path-free launch request.</param>
    /// <param name="cancellationToken">Cancels the bounded launch operation.</param>
    /// <returns>A closed safe result without an executable path or native error details.</returns>
    Task<BrowserWindowLaunchResult> LaunchAsync(
        BrowserWindowLaunchRequest request,
        CancellationToken cancellationToken);
}
