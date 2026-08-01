using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Persists exact per-device bindings in SQLite.</summary>
public sealed class BindingRepository(IDbContextFactory<KeyDeckDbContext> contextFactory) : IBindingRepository
{
    private const string TextActionPrefix = "text-v1:";
    private const string NotepadTextActionPrefix = "notepad-text-v1:";
    private const string SequenceActionPrefix = "sequence-v1:";
    private const string WebsiteActionPrefix = "website-v1:";
    private const string ControlledMediaActionPrefix = "media-v1:";
    private const int MaximumPersistedActionLength = 8_192;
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
        var activeLayerId = await GetActiveLayerIdAsync(context, cancellationToken).ConfigureAwait(false);
        var entities = await context.Bindings
            .AsNoTracking()
            .Where(binding => binding.LayerId == activeLayerId && binding.DeviceId == deviceId)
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
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await UpsertInContextAsync(context, binding, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static async Task UpsertInContextAsync(
        KeyDeckDbContext context,
        KeyBinding binding,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(binding);
        var persistedActionPath = NormalizeActionPath(binding.Action);
        var activeLayerId = await GetActiveLayerIdAsync(context, cancellationToken).ConfigureAwait(false);
        _ = await context.Bindings
            .Where(candidate =>
                candidate.Id != binding.Id &&
                candidate.LayerId == activeLayerId &&
                candidate.DeviceId == binding.DeviceId &&
                candidate.ScanCode == binding.Trigger.ScanCode &&
                candidate.IsExtended == binding.Trigger.IsExtended)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.Bindings
            .SingleOrDefaultAsync(
                candidate => candidate.Id == binding.Id && candidate.LayerId == activeLayerId,
                cancellationToken)
            .ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;

        if (entity is null)
        {
            entity = new BindingEntity
            {
                Id = binding.Id,
                LayerId = activeLayerId,
                Name = CreateBindingName(binding.Action, persistedActionPath),
                DeviceId = binding.DeviceId,
                TriggerKind = "KeyDown",
                ExecutablePath = persistedActionPath,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            context.Bindings.Add(entity);
        }

        entity.DeviceId = binding.DeviceId;
        entity.LayerId = activeLayerId;
        entity.ScanCode = binding.Trigger.ScanCode;
        entity.VirtualKey = binding.Trigger.VirtualKey;
        entity.IsExtended = binding.Trigger.IsExtended;
        entity.Modifiers = (int)binding.Trigger.Modifiers;
        entity.TriggerKind = binding.Trigger.Transition.ToString();
        entity.Name = CreateBindingName(binding.Action, persistedActionPath);
        entity.ExecutablePath = persistedActionPath;
        entity.IsEnabled = binding.IsEnabled;
        entity.AllowRepeat = binding.AllowRepeat;
        entity.Version = 1;
        entity.UpdatedAtUtc = now;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid bindingId, CancellationToken cancellationToken)
    {
        if (bindingId == Guid.Empty)
        {
            return false;
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var activeLayerId = await GetActiveLayerIdAsync(context, cancellationToken).ConfigureAwait(false);
        var target = await context.Bindings
            .AsNoTracking()
            .Where(binding => binding.Id == bindingId && binding.LayerId == activeLayerId)
            .Select(binding => new
            {
                binding.DeviceId,
                binding.LayerId,
                binding.ScanCode,
                binding.IsExtended,
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (target is null)
        {
            return false;
        }

        var deleted = await context.Bindings
            .Where(binding =>
                binding.LayerId == target.LayerId &&
                binding.DeviceId == target.DeviceId &&
                binding.ScanCode == target.ScanCode &&
                binding.IsExtended == target.IsExtended)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return deleted > 0;
    }

    internal static KeyBinding ToDomain(BindingEntity entity)
    {
        ValidatePersistedBinding(entity);

        var action = DeserializeAction(entity.ExecutablePath, (ushort)entity.VirtualKey);
        var transition = action is InsertTextAction or SequenceAction { StartsWithText: true }
            ? KeyTransition.Up
            : Enum.Parse<KeyTransition>(entity.TriggerKind, ignoreCase: false);
        return new KeyBinding(
            entity.Id,
            entity.DeviceId,
            new KeyTrigger(
                (ushort)entity.ScanCode,
                (ushort)entity.VirtualKey,
                entity.IsExtended,
                transition,
                (KeyModifiers)entity.Modifiers),
            action,
            entity.IsEnabled,
            entity.AllowRepeat);
    }

    private static async Task<Guid> GetActiveLayerIdAsync(
        KeyDeckDbContext context,
        CancellationToken cancellationToken)
    {
        var selectedValue = await context.AppSettings
            .AsNoTracking()
            .Where(setting => setting.Key == AutomationProfileRepository.SelectedProfileSettingKey)
            .Select(setting => setting.Value)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!Guid.TryParseExact(selectedValue, "D", out var profileId) || profileId == Guid.Empty)
        {
            throw new InvalidDataException("The selected automation profile is invalid.");
        }

        var activeLayerId = await context.AutomationProfiles
            .AsNoTracking()
            .Where(profile => profile.Id == profileId)
            .Select(profile => (Guid?)profile.ActiveLayerId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return activeLayerId is { } value && value != Guid.Empty
            ? value
            : throw new InvalidDataException("The active automation layer is invalid.");
    }

    private static void ValidatePersistedBinding(BindingEntity entity)
    {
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

        if (entity.Id == Guid.Empty || string.IsNullOrWhiteSpace(entity.DeviceId) ||
            entity.DeviceId.Length > 512)
        {
            throw new InvalidDataException("The persisted binding identity is invalid.");
        }

        if (!Enum.TryParse<KeyTransition>(entity.TriggerKind, ignoreCase: false, out var transition) ||
            !Enum.IsDefined(transition))
        {
            throw new InvalidDataException("The persisted binding trigger kind is invalid.");
        }

        if (entity.ScanCode is <= ushort.MinValue or > ushort.MaxValue ||
            entity.VirtualKey is <= ushort.MinValue or > ushort.MaxValue)
        {
            throw new InvalidDataException("The persisted binding key code is outside the supported range.");
        }

        var modifiers = (KeyModifiers)entity.Modifiers;
        if ((modifiers & ~validModifiers) != KeyModifiers.None)
        {
            throw new InvalidDataException("The persisted binding contains unknown modifier flags.");
        }

        if (entity.ExecutablePath.Length > MaximumPersistedActionLength ||
            !string.Equals(entity.ExecutablePath, "notepad.exe", StringComparison.OrdinalIgnoreCase) &&
            !ApprovedExecutablePolicy.TryNormalize(entity.ExecutablePath, out _) &&
            !ApprovedAudioFilePolicy.TryNormalize(entity.ExecutablePath, out _) &&
            !IsPersistedControlledMediaAction(entity.ExecutablePath) &&
            !IsPersistedWebsiteAction(entity.ExecutablePath) &&
            !IsPersistedTextAction(entity.ExecutablePath) &&
            !IsPersistedNotepadTextAction(entity.ExecutablePath) &&
            !IsPersistedSequenceAction(entity.ExecutablePath, (ushort)entity.VirtualKey))
        {
            throw new InvalidDataException("The persisted binding action is not permitted.");
        }

        if (entity.AllowRepeat)
        {
            throw new InvalidDataException("The persisted binding enables repeat, which is not permitted in Phase 1.");
        }
    }

    private static string CreateBindingName(BindingAction action, string actionPath) => action switch
    {
        PlayAudioAction => CreateBoundedName("Play ", Path.GetFileName(actionPath)),
        PlayControlledAudioAction => "Play controlled audio",
        PlayVideoAction => "Play controlled video",
        InsertTextAction => "Insert approved text",
        WriteNotepadTextAction => "Write approved text in Notepad",
        OpenWebsiteAction website => CreateBoundedName("Open ", new Uri(website.Url).Host),
        SequenceAction sequence => $"Sequence ({sequence.Actions.Count} actions)",
        LaunchApplicationAction when string.Equals(actionPath, "notepad.exe", StringComparison.OrdinalIgnoreCase) =>
            "Open Notepad",
        LaunchApplicationAction => CreateBoundedName("Open ", Path.GetFileNameWithoutExtension(actionPath)),
        _ => throw new ArgumentException("The binding action is not supported.", nameof(action)),
    };

    private static string CreateBoundedName(string prefix, string value)
    {
        const int maximumNameLength = 120;
        var availableLength = maximumNameLength - prefix.Length;
        return prefix + (value.Length <= availableLength ? value : value[..availableLength]);
    }

    internal static string NormalizeActionPath(BindingAction action)
    {
        if (action is LaunchApplicationAction applicationAction)
        {
            if (string.Equals(applicationAction.ExecutablePath, "notepad.exe", StringComparison.OrdinalIgnoreCase))
            {
                return "notepad.exe";
            }

            return ApprovedExecutablePolicy.TryNormalize(applicationAction.ExecutablePath, out var executablePath)
                ? executablePath
                : throw new ArgumentException("The binding executable path is not permitted.", nameof(action));
        }

        if (action is PlayAudioAction audioAction)
        {
            return ApprovedAudioFilePolicy.TryNormalize(audioAction.FilePath, out var audioPath)
                ? audioPath
                : throw new ArgumentException("The binding audio path is not permitted.", nameof(action));
        }

        if (action is PlayControlledAudioAction controlledAudio)
        {
            return ControlledMediaActionPrefix + "audio:" + controlledAudio.MediaReferenceId;
        }

        if (action is PlayVideoAction controlledVideo)
        {
            return ControlledMediaActionPrefix + "video:" + controlledVideo.MediaReferenceId;
        }

        if (action is InsertTextAction textAction)
        {
            return TextActionPrefix + textAction.Text;
        }

        if (action is WriteNotepadTextAction notepadTextAction)
        {
            return NotepadTextActionPrefix + notepadTextAction.Text;
        }

        if (action is OpenWebsiteAction websiteAction)
        {
            return WebsiteActionPrefix + websiteAction.Url;
        }

        if (action is SequenceAction sequenceAction)
        {
            var payload = new PersistedSequence(
                sequenceAction.Actions.Select(ToPersistedSequenceAction).ToArray());
            var value = SequenceActionPrefix + JsonSerializer.Serialize(payload);
            return value.Length <= MaximumPersistedActionLength
                ? value
                : throw new ArgumentException("The sequence payload exceeds the persistence boundary.", nameof(action));
        }

        throw new ArgumentException("The binding action is not supported.", nameof(action));
    }

    private static bool IsPersistedTextAction(string value)
    {
        if (!value.StartsWith(TextActionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            _ = new InsertTextAction(value[TextActionPrefix.Length..]);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsPersistedNotepadTextAction(string value)
    {
        if (!value.StartsWith(NotepadTextActionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            _ = new WriteNotepadTextAction(value[NotepadTextActionPrefix.Length..]);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static BindingAction DeserializeAction(string value, ushort triggerVirtualKey)
    {
        if (string.Equals(value, "notepad.exe", StringComparison.OrdinalIgnoreCase))
        {
            return LaunchApplicationAction.CreateNotepad();
        }

        if (value.StartsWith(TextActionPrefix, StringComparison.Ordinal))
        {
            return new InsertTextAction(
                value[TextActionPrefix.Length..],
                InsertTextAction.IsCharacterProducingVirtualKey(triggerVirtualKey));
        }

        if (value.StartsWith(NotepadTextActionPrefix, StringComparison.Ordinal))
        {
            return new WriteNotepadTextAction(value[NotepadTextActionPrefix.Length..]);
        }

        if (value.StartsWith(WebsiteActionPrefix, StringComparison.Ordinal))
        {
            return new OpenWebsiteAction(value[WebsiteActionPrefix.Length..]);
        }

        if (value.StartsWith(SequenceActionPrefix, StringComparison.Ordinal))
        {
            return DeserializeSequence(value, triggerVirtualKey);
        }

        if (value.StartsWith(ControlledMediaActionPrefix, StringComparison.Ordinal))
        {
            var payload = value[ControlledMediaActionPrefix.Length..];
            if (payload.StartsWith("audio:", StringComparison.Ordinal))
            {
                return new PlayControlledAudioAction(payload["audio:".Length..]);
            }

            if (payload.StartsWith("video:", StringComparison.Ordinal))
            {
                return new PlayVideoAction(payload["video:".Length..]);
            }

            throw new InvalidDataException("The persisted controlled-media action is invalid.");
        }

        return ApprovedAudioFilePolicy.TryNormalize(value, out var audioPath)
            ? new PlayAudioAction(audioPath)
            : new LaunchApplicationAction(value);
    }

    private static bool IsPersistedWebsiteAction(string value)
    {
        if (!value.StartsWith(WebsiteActionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return ApprovedWebsitePolicy.TryNormalize(value[WebsiteActionPrefix.Length..], out var normalizedUrl) &&
               string.Equals(value, WebsiteActionPrefix + normalizedUrl, StringComparison.Ordinal);
    }

    private static bool IsPersistedControlledMediaAction(string value)
    {
        if (!value.StartsWith(ControlledMediaActionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var payload = value[ControlledMediaActionPrefix.Length..];
        try
        {
            _ = payload.StartsWith("audio:", StringComparison.Ordinal)
                ? (BindingAction)new PlayControlledAudioAction(payload["audio:".Length..])
                : payload.StartsWith("video:", StringComparison.Ordinal)
                    ? new PlayVideoAction(payload["video:".Length..])
                    : throw new ArgumentException("Unknown controlled-media kind.");
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static SequenceAction DeserializeSequence(string value, ushort triggerVirtualKey)
    {
        if (value.Length > MaximumPersistedActionLength)
        {
            throw new InvalidDataException("The persisted sequence exceeds the size boundary.");
        }

        PersistedSequence? payload;
        try
        {
            payload = JsonSerializer.Deserialize<PersistedSequence>(value[SequenceActionPrefix.Length..]);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The persisted sequence payload is invalid.", exception);
        }

        if (payload?.Actions is null)
        {
            throw new InvalidDataException("The persisted sequence payload is incomplete.");
        }

        return new SequenceAction(payload.Actions.Select((action, index) =>
            FromPersistedSequenceAction(action, triggerVirtualKey, index)));
    }

    private static PersistedSequenceAction ToPersistedSequenceAction(BindingAction action) => action switch
    {
        LaunchApplicationAction application when string.Equals(
            application.ExecutablePath, "notepad.exe", StringComparison.OrdinalIgnoreCase) =>
            new PersistedSequenceAction("notepad"),
        LaunchApplicationAction application =>
            new PersistedSequenceAction("application", application.ExecutablePath),
        PlayAudioAction audio => new PersistedSequenceAction("audio", audio.FilePath),
        InsertTextAction text => new PersistedSequenceAction("text", text.Text),
        DelayAction delay => new PersistedSequenceAction("delay", DelayMilliseconds: delay.Milliseconds),
        _ => throw new ArgumentException("The sequence contains an unsupported action.", nameof(action)),
    };

    private static BindingAction FromPersistedSequenceAction(
        PersistedSequenceAction action,
        ushort triggerVirtualKey,
        int index) => action.Kind switch
        {
            "notepad" when action.Value is null => LaunchApplicationAction.CreateNotepad(),
            "application" when ApprovedExecutablePolicy.TryNormalize(action.Value, out var executablePath) =>
                new LaunchApplicationAction(executablePath),
            "audio" when ApprovedAudioFilePolicy.TryNormalize(action.Value, out var audioFilePath) =>
                new PlayAudioAction(audioFilePath),
            "text" when action.Value is { } text => new InsertTextAction(
                text,
                index == 0 && InsertTextAction.IsCharacterProducingVirtualKey(triggerVirtualKey)),
            "delay" when action.Value is null && action.DelayMilliseconds is { } milliseconds =>
                new DelayAction(milliseconds),
            _ => throw new InvalidDataException("The persisted sequence contains an unsupported action."),
        };

    private static bool IsPersistedSequenceAction(string value, ushort triggerVirtualKey)
    {
        if (!value.StartsWith(SequenceActionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            _ = DeserializeSequence(value, triggerVirtualKey);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException)
        {
            return false;
        }
    }

    private sealed record PersistedSequence(IReadOnlyList<PersistedSequenceAction> Actions);

    private sealed record PersistedSequenceAction(
        string Kind,
        string? Value = null,
        int? DelayMilliseconds = null);
}
