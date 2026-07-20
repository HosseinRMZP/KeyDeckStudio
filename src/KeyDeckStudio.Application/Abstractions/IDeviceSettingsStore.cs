namespace KeyDeckStudio.Application.Abstractions;

/// <summary>Persists user-facing settings for stable physical keyboard identifiers.</summary>
public interface IDeviceSettingsStore
{
    /// <summary>Gets settings for the requested device identifiers.</summary>
    Task<IReadOnlyDictionary<string, DeviceSettings>> GetForDevicesAsync(
        IEnumerable<string> deviceIds,
        CancellationToken cancellationToken);

    /// <summary>Sets or clears a user-facing nickname.</summary>
    Task SetNicknameAsync(string deviceId, string? nickname, CancellationToken cancellationToken);

    /// <summary>Sets the selected versioned layout identifier.</summary>
    Task SetLayoutAsync(string deviceId, string layoutId, CancellationToken cancellationToken);
}

/// <summary>Contains persisted presentation settings for one keyboard.</summary>
public sealed record DeviceSettings(string DeviceId, string? Nickname, string LayoutId);
