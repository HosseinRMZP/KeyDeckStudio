using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Automation;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Persists bounded machine-local automation profiles and layers.</summary>
public sealed class AutomationProfileRepository(IDbContextFactory<KeyDeckDbContext> contextFactory)
    : IAutomationProfileRepository
{
    internal const string SelectedProfileSettingKey = "SelectedAutomationProfileId";
    internal const int MaximumProfiles = 16;

    /// <inheritdoc />
    public async Task<AutomationProfileCatalog> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await LoadCollectionAsync(context, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<AutomationProfileWriteResult> CreateProfileAsync(
        string name,
        CancellationToken cancellationToken)
    {
        ValidateProfileName(name);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var profiles = await context.AutomationProfiles.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (profiles.Count >= MaximumProfiles)
        {
            return await ResultAsync(AutomationProfileWriteStatus.LimitExceeded, cancellationToken).ConfigureAwait(false);
        }

        if (profiles.Any(profile => string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return await ResultAsync(AutomationProfileWriteStatus.NameConflict, cancellationToken).ConfigureAwait(false);
        }

        var now = DateTimeOffset.UtcNow;
        var profileId = Guid.NewGuid();
        var layerId = Guid.NewGuid();
        context.AutomationProfiles.Add(new AutomationProfileEntity
        {
            Id = profileId,
            Version = AutomationProfile.CurrentVersion,
            Name = name,
            Revision = 1,
            DefaultLayerId = layerId,
            ActiveLayerId = layerId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        });
        context.AutomationLayers.Add(new AutomationLayerEntity
        {
            Id = layerId,
            ProfileId = profileId,
            Name = "Default",
            IsEnabled = true,
            SortOrder = 0,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        });
        await SetSelectedProfileAsync(context, profileId, now, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return await ResultAsync(AutomationProfileWriteStatus.Succeeded, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<AutomationProfileWriteResult> RenameProfileAsync(
        Guid profileId,
        string name,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        ValidateProfileName(name);
        return MutateProfileAsync(profileId, expectedRevision, async (context, profile, now, token) =>
        {
            var names = await context.AutomationProfiles
                .Where(candidate => candidate.Id != profileId)
                .Select(candidate => candidate.Name)
                .ToListAsync(token)
                .ConfigureAwait(false);
            if (names.Any(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
            {
                return AutomationProfileWriteStatus.NameConflict;
            }

            profile.Name = name;
            profile.Revision++;
            profile.UpdatedAtUtc = now;
            return AutomationProfileWriteStatus.Succeeded;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AutomationProfileWriteResult> DeleteProfileAsync(
        Guid profileId,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var profiles = await context.AutomationProfiles
            .OrderBy(profile => profile.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var target = profiles.SingleOrDefault(profile => profile.Id == profileId);
        if (target is null)
        {
            return await ResultAsync(AutomationProfileWriteStatus.NotFound, cancellationToken).ConfigureAwait(false);
        }

        if (target.Revision != expectedRevision)
        {
            return await ResultAsync(AutomationProfileWriteStatus.RevisionConflict, cancellationToken).ConfigureAwait(false);
        }

        if (profiles.Count == 1)
        {
            return await ResultAsync(AutomationProfileWriteStatus.LastProfileProtected, cancellationToken).ConfigureAwait(false);
        }

        var selectedId = await ReadSelectedProfileIdAsync(context, cancellationToken).ConfigureAwait(false);
        var targetLayerIds = await context.AutomationLayers
            .Where(layer => layer.ProfileId == target.Id)
            .Select(layer => layer.Id)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        _ = await context.Bindings
            .Where(binding => targetLayerIds.Contains(binding.LayerId))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        context.AutomationProfiles.Remove(target);
        if (selectedId == target.Id)
        {
            await SetSelectedProfileAsync(
                    context,
                    profiles.First(profile => profile.Id != target.Id).Id,
                    DateTimeOffset.UtcNow,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return await ResultAsync(AutomationProfileWriteStatus.Succeeded, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<AutomationProfileWriteResult> SelectProfileAsync(
        Guid profileId,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var profile = await context.AutomationProfiles
            .SingleOrDefaultAsync(candidate => candidate.Id == profileId, cancellationToken)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return await ResultAsync(AutomationProfileWriteStatus.NotFound, cancellationToken).ConfigureAwait(false);
        }

        if (profile.Revision != expectedRevision)
        {
            return await ResultAsync(AutomationProfileWriteStatus.RevisionConflict, cancellationToken).ConfigureAwait(false);
        }

        await SetSelectedProfileAsync(context, profileId, DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return await ResultAsync(AutomationProfileWriteStatus.Succeeded, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<AutomationProfileWriteResult> CreateLayerAsync(
        Guid profileId,
        string name,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        ValidateLayerName(name);
        return MutateProfileAsync(profileId, expectedRevision, async (context, profile, now, token) =>
        {
            var layers = await context.AutomationLayers
                .Where(layer => layer.ProfileId == profileId)
                .ToListAsync(token)
                .ConfigureAwait(false);
            if (layers.Count >= AutomationProfile.MaximumLayers)
            {
                return AutomationProfileWriteStatus.LimitExceeded;
            }

            if (layers.Any(layer => string.Equals(layer.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return AutomationProfileWriteStatus.NameConflict;
            }

            context.AutomationLayers.Add(new AutomationLayerEntity
            {
                Id = Guid.NewGuid(),
                ProfileId = profileId,
                Name = name,
                IsEnabled = true,
                SortOrder = layers.Count == 0 ? 0 : layers.Max(layer => layer.SortOrder) + 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            });
            profile.Revision++;
            profile.UpdatedAtUtc = now;
            return AutomationProfileWriteStatus.Succeeded;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AutomationProfileWriteResult> RenameLayerAsync(
        Guid profileId,
        Guid layerId,
        string name,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        ValidateLayerName(name);
        return MutateProfileAsync(profileId, expectedRevision, async (context, profile, now, token) =>
        {
            var layers = await context.AutomationLayers
                .Where(layer => layer.ProfileId == profileId)
                .ToListAsync(token)
                .ConfigureAwait(false);
            var layer = layers.SingleOrDefault(candidate => candidate.Id == layerId);
            if (layer is null)
            {
                return AutomationProfileWriteStatus.NotFound;
            }

            if (layers.Any(candidate => candidate.Id != layerId &&
                                        string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return AutomationProfileWriteStatus.NameConflict;
            }

            layer.Name = name;
            layer.UpdatedAtUtc = now;
            profile.Revision++;
            profile.UpdatedAtUtc = now;
            return AutomationProfileWriteStatus.Succeeded;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AutomationProfileWriteResult> DeleteLayerAsync(
        Guid profileId,
        Guid layerId,
        long expectedRevision,
        CancellationToken cancellationToken) =>
        MutateProfileAsync(profileId, expectedRevision, async (context, profile, now, token) =>
        {
            var layers = await context.AutomationLayers
                .Where(layer => layer.ProfileId == profileId)
                .ToListAsync(token)
                .ConfigureAwait(false);
            var layer = layers.SingleOrDefault(candidate => candidate.Id == layerId);
            if (layer is null)
            {
                return AutomationProfileWriteStatus.NotFound;
            }

            if (layer.Id == profile.DefaultLayerId)
            {
                return AutomationProfileWriteStatus.DefaultLayerProtected;
            }

            if (layers.Count == 1)
            {
                return AutomationProfileWriteStatus.LastLayerProtected;
            }

            _ = await context.Bindings
                .Where(binding => binding.LayerId == layer.Id)
                .ExecuteDeleteAsync(token)
                .ConfigureAwait(false);
            context.AutomationLayers.Remove(layer);
            if (profile.ActiveLayerId == layer.Id)
            {
                profile.ActiveLayerId = profile.DefaultLayerId;
            }

            profile.Revision++;
            profile.UpdatedAtUtc = now;
            return AutomationProfileWriteStatus.Succeeded;
        }, cancellationToken);

    /// <inheritdoc />
    public Task<AutomationProfileWriteResult> SwitchLayerAsync(
        Guid profileId,
        Guid layerId,
        long expectedRevision,
        CancellationToken cancellationToken) =>
        MutateProfileAsync(profileId, expectedRevision, async (context, profile, now, token) =>
        {
            var layer = await context.AutomationLayers
                .SingleOrDefaultAsync(candidate => candidate.ProfileId == profileId && candidate.Id == layerId, token)
                .ConfigureAwait(false);
            if (layer is null)
            {
                return AutomationProfileWriteStatus.NotFound;
            }

            if (!layer.IsEnabled)
            {
                return AutomationProfileWriteStatus.DisabledLayer;
            }

            if (profile.ActiveLayerId != layer.Id)
            {
                if (profile.Revision == long.MaxValue)
                {
                    return AutomationProfileWriteStatus.Invalid;
                }

                profile.ActiveLayerId = layer.Id;
                profile.Revision++;
                profile.UpdatedAtUtc = now;
            }

            return AutomationProfileWriteStatus.Succeeded;
        }, cancellationToken);

    private async Task<AutomationProfileWriteResult> MutateProfileAsync(
        Guid profileId,
        long expectedRevision,
        Func<KeyDeckDbContext, AutomationProfileEntity, DateTimeOffset, CancellationToken,
            Task<AutomationProfileWriteStatus>> mutation,
        CancellationToken cancellationToken)
    {
        if (profileId == Guid.Empty || expectedRevision < 1)
        {
            return await ResultAsync(AutomationProfileWriteStatus.Invalid, cancellationToken).ConfigureAwait(false);
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var profile = await context.AutomationProfiles
            .SingleOrDefaultAsync(candidate => candidate.Id == profileId, cancellationToken)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return await ResultAsync(AutomationProfileWriteStatus.NotFound, cancellationToken).ConfigureAwait(false);
        }

        if (profile.Revision != expectedRevision)
        {
            return await ResultAsync(AutomationProfileWriteStatus.RevisionConflict, cancellationToken).ConfigureAwait(false);
        }

        var status = await mutation(context, profile, DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false);
        if (status != AutomationProfileWriteStatus.Succeeded)
        {
            return await ResultAsync(status, cancellationToken).ConfigureAwait(false);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return await ResultAsync(status, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AutomationProfileWriteResult> ResultAsync(
        AutomationProfileWriteStatus status,
        CancellationToken cancellationToken) =>
        new(status, await GetAllAsync(cancellationToken).ConfigureAwait(false));

    private static async Task<AutomationProfileCatalog> LoadCollectionAsync(
        KeyDeckDbContext context,
        CancellationToken cancellationToken)
    {
        var profileEntities = await context.AutomationProfiles
            .AsNoTracking()
            .OrderBy(profile => profile.Id)
            .Take(MaximumProfiles + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (profileEntities.Count is < 1 or > MaximumProfiles)
        {
            throw new InvalidDataException("The persisted automation-profile count is invalid.");
        }

        var layerEntities = await context.AutomationLayers
            .AsNoTracking()
            .OrderBy(layer => layer.SortOrder)
            .ThenBy(layer => layer.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var bindingEntities = await context.Bindings
            .AsNoTracking()
            .OrderBy(binding => binding.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var selectedId = await ReadSelectedProfileIdAsync(context, cancellationToken).ConfigureAwait(false);

        try
        {
            var profiles = profileEntities.Select(profile =>
            {
                var layers = layerEntities
                    .Where(layer => layer.ProfileId == profile.Id)
                    .Select(layer => new AutomationLayer(
                        layer.Id,
                        layer.Name,
                        bindingEntities.Where(binding => binding.LayerId == layer.Id).Select(BindingRepository.ToDomain),
                        layer.IsEnabled))
                    .ToArray();
                return new AutomationProfile(
                    profile.Version,
                    profile.Id,
                    profile.Name,
                    layers,
                    profile.DefaultLayerId,
                    profile.ActiveLayerId,
                    profile.Revision);
            }).ToArray();

            if (!profiles.Any(profile => profile.Id == selectedId))
            {
                throw new InvalidDataException("The selected automation profile is missing.");
            }

            return new AutomationProfileCatalog(profiles, selectedId);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("The persisted automation profile is invalid.", exception);
        }
    }

    private static async Task<Guid> ReadSelectedProfileIdAsync(
        KeyDeckDbContext context,
        CancellationToken cancellationToken)
    {
        var value = await context.AppSettings
            .AsNoTracking()
            .Where(setting => setting.Key == SelectedProfileSettingKey)
            .Select(setting => setting.Value)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return Guid.TryParseExact(value, "D", out var profileId) && profileId != Guid.Empty
            ? profileId
            : throw new InvalidDataException("The selected automation-profile setting is invalid.");
    }

    private static async Task SetSelectedProfileAsync(
        KeyDeckDbContext context,
        Guid profileId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var setting = await context.AppSettings
            .SingleOrDefaultAsync(candidate => candidate.Key == SelectedProfileSettingKey, cancellationToken)
            .ConfigureAwait(false);
        if (setting is null)
        {
            setting = new AppSettingEntity { Key = SelectedProfileSettingKey, Value = profileId.ToString("D") };
            context.AppSettings.Add(setting);
        }

        setting.Value = profileId.ToString("D");
        setting.UpdatedAtUtc = now;
    }

    private static void ValidateProfileName(string name)
    {
        var layer = new AutomationLayer(Guid.NewGuid(), "Default", []);
        _ = new AutomationProfile(1, Guid.NewGuid(), name, [layer], layer.Id, layer.Id, 1);
    }

    private static void ValidateLayerName(string name) =>
        _ = new AutomationLayer(Guid.NewGuid(), name, []);
}
