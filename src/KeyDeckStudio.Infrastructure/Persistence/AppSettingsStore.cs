using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Persists typed Agent settings in the SQLite AppSettings table.</summary>
public sealed class AppSettingsStore(IDbContextFactory<KeyDeckDbContext> contextFactory) : IAppSettingsStore
{
    private const string SelectedDeviceIdKey = "SelectedDeviceId";
    private const int MaximumDeviceIdLength = 128;

    /// <inheritdoc />
    public async Task<string?> GetSelectedDeviceIdAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var value = await context.AppSettings
            .AsNoTracking()
            .Where(setting => setting.Key == SelectedDeviceIdKey)
            .Select(setting => setting.Value)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (value is null)
        {
            return null;
        }

        ValidateDeviceId(value, persistedValue: true);
        return value;
    }

    /// <inheritdoc />
    public async Task SetSelectedDeviceIdAsync(string deviceId, CancellationToken cancellationToken)
    {
        ValidateDeviceId(deviceId, persistedValue: false);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var setting = await context.AppSettings
            .SingleOrDefaultAsync(candidate => candidate.Key == SelectedDeviceIdKey, cancellationToken)
            .ConfigureAwait(false);

        if (setting is null)
        {
            setting = new AppSettingEntity
            {
                Key = SelectedDeviceIdKey,
                Value = deviceId,
            };
            context.AppSettings.Add(setting);
        }

        setting.Value = deviceId;
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateDeviceId(string? deviceId, bool persistedValue)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || deviceId.Length > MaximumDeviceIdLength)
        {
            if (persistedValue)
            {
                throw new InvalidDataException("The persisted selected-device identifier is invalid.");
            }

            throw new ArgumentException("The device identifier is missing or too long.", nameof(deviceId));
        }
    }
}
