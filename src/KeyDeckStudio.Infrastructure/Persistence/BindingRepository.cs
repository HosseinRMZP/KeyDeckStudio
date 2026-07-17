using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Persists exact per-device bindings in SQLite.</summary>
public sealed class BindingRepository(IDbContextFactory<KeyDeckDbContext> contextFactory) : IBindingRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<KeyBinding>> GetForDeviceAsync(
        string deviceId,
        int maximumCount,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumCount, 256);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entities = await context.Bindings
            .AsNoTracking()
            .Where(binding => binding.DeviceId == deviceId)
            .OrderBy(binding => binding.Id)
            .Take(maximumCount)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return entities.Select(ToDomain).ToArray();
    }

    /// <inheritdoc />
    public async Task UpsertAsync(KeyBinding binding, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(binding);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await context.Bindings
            .SingleOrDefaultAsync(candidate => candidate.Id == binding.Id, cancellationToken)
            .ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;

        if (entity is null)
        {
            entity = new BindingEntity
            {
                Id = binding.Id,
                Name = "Open Notepad",
                DeviceId = binding.DeviceId,
                TriggerKind = "KeyDown",
                ExecutablePath = binding.Action.ExecutablePath,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            context.Bindings.Add(entity);
        }

        entity.DeviceId = binding.DeviceId;
        entity.ScanCode = binding.Trigger.ScanCode;
        entity.VirtualKey = binding.Trigger.VirtualKey;
        entity.IsExtended = binding.Trigger.IsExtended;
        entity.Modifiers = (int)binding.Trigger.Modifiers;
        entity.TriggerKind = binding.Trigger.Transition.ToString();
        entity.ExecutablePath = binding.Action.ExecutablePath;
        entity.IsEnabled = binding.IsEnabled;
        entity.AllowRepeat = binding.AllowRepeat;
        entity.Version = 1;
        entity.UpdatedAtUtc = now;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid bindingId, CancellationToken cancellationToken)
    {
        if (bindingId == Guid.Empty)
        {
            return false;
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var deleted = await context.Bindings
            .Where(binding => binding.Id == bindingId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        return deleted > 0;
    }

    private static KeyBinding ToDomain(BindingEntity entity)
    {
        ValidatePersistedBinding(entity);

        return new KeyBinding(
            entity.Id,
            entity.DeviceId,
            new KeyTrigger(
                (ushort)entity.ScanCode,
                (ushort)entity.VirtualKey,
                entity.IsExtended,
                KeyTransition.Down,
                (KeyModifiers)entity.Modifiers),
            LaunchApplicationAction.CreateNotepad(),
            entity.IsEnabled,
            entity.AllowRepeat);
    }

    private static void ValidatePersistedBinding(BindingEntity entity)
    {
        const int numpadOneScanCode = 0x4f;
        const int virtualKeyEnd = 0x23;
        const int virtualKeyNumpadOne = 0x61;
        const KeyModifiers validModifiers =
            KeyModifiers.Shift |
            KeyModifiers.Control |
            KeyModifiers.Alt |
            KeyModifiers.Windows |
            KeyModifiers.NumLock;

        if (entity.Version != 1)
        {
            throw new InvalidDataException("The persisted binding version is unsupported.");
        }

        if (entity.Id == Guid.Empty || string.IsNullOrWhiteSpace(entity.DeviceId) || entity.DeviceId.Length > 128)
        {
            throw new InvalidDataException("The persisted binding identity is invalid.");
        }

        if (!string.Equals(entity.TriggerKind, nameof(KeyTransition.Down), StringComparison.Ordinal))
        {
            throw new InvalidDataException("The persisted binding trigger kind is invalid.");
        }

        if (entity.ScanCode is < ushort.MinValue or > ushort.MaxValue ||
            entity.VirtualKey is < ushort.MinValue or > ushort.MaxValue)
        {
            throw new InvalidDataException("The persisted binding key code is outside the supported range.");
        }

        if (entity.ScanCode != numpadOneScanCode ||
            entity.IsExtended ||
            entity.VirtualKey is not (virtualKeyNumpadOne or virtualKeyEnd))
        {
            throw new InvalidDataException("The persisted binding is not the physical Phase 1 Numpad 1 key.");
        }

        var modifiers = (KeyModifiers)entity.Modifiers;
        if ((modifiers & ~validModifiers) != KeyModifiers.None)
        {
            throw new InvalidDataException("The persisted binding contains unknown modifier flags.");
        }

        if (!string.Equals(entity.ExecutablePath, "notepad.exe", StringComparison.Ordinal))
        {
            throw new InvalidDataException("The persisted binding action is not permitted in Phase 1.");
        }

        if (entity.AllowRepeat)
        {
            throw new InvalidDataException("The persisted binding enables repeat, which is not permitted in Phase 1.");
        }
    }
}
