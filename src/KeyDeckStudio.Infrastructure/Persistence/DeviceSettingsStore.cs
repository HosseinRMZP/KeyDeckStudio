using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Stores per-device presentation settings in the existing AppSettings table.</summary>
public sealed class DeviceSettingsStore(IDbContextFactory<KeyDeckDbContext> contextFactory) : IDeviceSettingsStore
{
    private const string KeyPrefix = "DeviceSettings.";
    private const string DefaultLayoutId = "standalone-numpad";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, DeviceSettings>> GetForDevicesAsync(
        IEnumerable<string> deviceIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deviceIds);
        var ids = deviceIds.Distinct(StringComparer.Ordinal).ToArray();
        var keys = ids.ToDictionary(CreateKey, id => id, StringComparer.Ordinal);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var rows = await context.AppSettings
            .AsNoTracking()
            .Where(setting => keys.Keys.Contains(setting.Key))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var result = ids.ToDictionary(
            id => id,
            id => new DeviceSettings(id, Nickname: null, DefaultLayoutId),
            StringComparer.Ordinal);

        foreach (var row in rows)
        {
            var stored = JsonSerializer.Deserialize<DeviceSettings>(row.Value, JsonOptions)
                ?? throw new InvalidDataException("Stored device settings cannot be null.");
            if (!keys.TryGetValue(row.Key, out var expectedId) ||
                !string.Equals(stored.DeviceId, expectedId, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Stored device settings do not match their key.");
            }

            ValidateStoredSettings(stored);

            result[stored.DeviceId] = stored;
        }

        return result;
    }

    /// <inheritdoc />
    public async Task SetNicknameAsync(
        string deviceId,
        string? nickname,
        CancellationToken cancellationToken)
    {
        ValidateDeviceId(deviceId);
        nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname.Trim();
        if (nickname is { Length: > 64 } || nickname?.Any(char.IsControl) == true)
        {
            throw new ArgumentException("Nickname must be at most 64 printable characters.", nameof(nickname));
        }

        var current = await GetOneAsync(deviceId, cancellationToken).ConfigureAwait(false);
        await UpsertAsync(current with { Nickname = nickname }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetLayoutAsync(
        string deviceId,
        string layoutId,
        CancellationToken cancellationToken)
    {
        ValidateDeviceId(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutId);
        if (layoutId.Length > 80 || layoutId.Any(char.IsControl))
        {
            throw new ArgumentException("Layout identifier is invalid.", nameof(layoutId));
        }
        var current = await GetOneAsync(deviceId, cancellationToken).ConfigureAwait(false);
        await UpsertAsync(current with { LayoutId = layoutId }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DeviceSettings> GetOneAsync(string deviceId, CancellationToken cancellationToken)
    {
        var all = await GetForDevicesAsync([deviceId], cancellationToken).ConfigureAwait(false);
        return all[deviceId];
    }

    private async Task UpsertAsync(DeviceSettings settings, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var key = CreateKey(settings.DeviceId);
        var serialized = JsonSerializer.Serialize(settings, JsonOptions);
        var row = await context.AppSettings.SingleOrDefaultAsync(item => item.Key == key, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            row = new AppSettingEntity { Key = key, Value = serialized };
            context.AppSettings.Add(row);
        }

        row.Value = serialized;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string CreateKey(string deviceId)
    {
        ValidateDeviceId(deviceId);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(deviceId));
        return KeyPrefix + Convert.ToHexString(hash);
    }

    private static void ValidateDeviceId(string deviceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        if (deviceId.Length > 512)
        {
            throw new ArgumentException("Device identifier is too long.", nameof(deviceId));
        }
    }

    private static void ValidateStoredSettings(DeviceSettings settings)
    {
        if (settings.Nickname is { Length: > 64 } || settings.Nickname?.Any(char.IsControl) == true ||
            string.IsNullOrWhiteSpace(settings.LayoutId) || settings.LayoutId.Length > 80 ||
            settings.LayoutId.Any(char.IsControl))
        {
            throw new InvalidDataException("Stored device settings are invalid.");
        }
    }
}
