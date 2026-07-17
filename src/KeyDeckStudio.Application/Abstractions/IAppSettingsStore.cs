namespace KeyDeckStudio.Application.Abstractions;

/// <summary>Persists the small, typed set of Agent-owned application settings.</summary>
public interface IAppSettingsStore
{
    /// <summary>Gets the stable identifier of the last selected keyboard.</summary>
    /// <param name="cancellationToken">Cancellation token for the persistence operation.</param>
    /// <returns>The selected device identifier, or <see langword="null"/> when none was saved.</returns>
    Task<string?> GetSelectedDeviceIdAsync(CancellationToken cancellationToken);

    /// <summary>Persists the stable identifier of the selected keyboard.</summary>
    /// <param name="deviceId">Stable device identifier.</param>
    /// <param name="cancellationToken">Cancellation token for the persistence operation.</param>
    Task SetSelectedDeviceIdAsync(string deviceId, CancellationToken cancellationToken);
}
