using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Unregistered strict persistence adapter for inert approved-plan binding drafts.</summary>
public sealed class AutomationPlanBindingDraftWriter(
    IDbContextFactory<KeyDeckDbContext> contextFactory) :
    IAutomationPlanBindingWriter,
    IAutomationPlanBindingDraftReader
{
    internal const int CurrentSchemaVersion = 1;
    internal const int MaximumPayloadLength = 65_536;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 12,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <inheritdoc />
    public async Task<StoredAutomationPlanBindingDraft?> GetAsync(
        Guid bindingId,
        CancellationToken cancellationToken)
    {
        if (bindingId == Guid.Empty)
        {
            throw new ArgumentException("A binding ID is required.", nameof(bindingId));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.AutomationPlanBindingDrafts
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == bindingId, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return null;
        }

        var binding = ValidateStoredEntity(entity);
        return new StoredAutomationPlanBindingDraft(
            entity.PlanId,
            entity.PlanRevision,
            binding,
            entity.AssignmentRevision,
            entity.UpdatedAtUtc);
    }

    /// <inheritdoc />
    public async Task<AutomationPlanBindingWriteResult> WriteAsync(
        AutomationPlanBindingWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        cancellationToken.ThrowIfCancellationRequested();
        var payload = SerializeBinding(request.Binding);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.AutomationPlanBindingDrafts
            .SingleOrDefaultAsync(candidate => candidate.Id == request.Binding.Id, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
        {
            if (request.ExpectedAssignmentRevision != 0)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return new AutomationPlanBindingWriteResult(
                    AutomationPlanBindingWriteStatus.StaleRevision);
            }

            context.AutomationPlanBindingDrafts.Add(CreateEntity(request, payload));
        }
        else
        {
            ValidateStoredEntity(entity);
            var existing = EvaluateExisting(entity, request, payload);
            if (existing is not null)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return existing;
            }

            Apply(entity, request, payload);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new AutomationPlanBindingWriteResult(
                AutomationPlanBindingWriteStatus.Applied,
                entity?.AssignmentRevision ?? 1);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateAsync(request, payload, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateAsync(request, payload, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<AutomationPlanBindingWriteResult> ReevaluateAsync(
        AutomationPlanBindingWriteRequest request,
        string payload,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.AutomationPlanBindingDrafts
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == request.Binding.Id, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            var triggerConflict = await context.AutomationPlanBindingDrafts.AsNoTracking().AnyAsync(
                candidate => candidate.DeviceId == request.Binding.DeviceId &&
                    candidate.ScanCode == request.Binding.Trigger.ScanCode &&
                    candidate.IsExtended == request.Binding.Trigger.IsExtended,
                cancellationToken).ConfigureAwait(false);
            return new AutomationPlanBindingWriteResult(
                triggerConflict
                    ? AutomationPlanBindingWriteStatus.Conflict
                    : AutomationPlanBindingWriteStatus.StaleRevision);
        }

        ValidateStoredEntity(entity);
        return EvaluateExisting(entity, request, payload) ??
            new AutomationPlanBindingWriteResult(AutomationPlanBindingWriteStatus.StaleRevision);
    }

    private static AutomationPlanBindingDraftEntity CreateEntity(
        AutomationPlanBindingWriteRequest request,
        string payload) => new()
        {
            Id = request.Binding.Id,
            SchemaVersion = CurrentSchemaVersion,
            PlanId = request.PlanId,
            PlanRevision = request.PlanRevision,
            DeviceId = request.Binding.DeviceId,
            ScanCode = request.Binding.Trigger.ScanCode,
            IsExtended = request.Binding.Trigger.IsExtended,
            PayloadJson = payload,
            AssignmentRevision = 1,
            LastOperationId = request.OperationId,
            LastExpectedAssignmentRevision = request.ExpectedAssignmentRevision,
            UpdatedAtUtc = DateTimeOffset.UtcNow,
        };

    private static void Apply(
        AutomationPlanBindingDraftEntity entity,
        AutomationPlanBindingWriteRequest request,
        string payload)
    {
        entity.SchemaVersion = CurrentSchemaVersion;
        entity.PlanId = request.PlanId;
        entity.PlanRevision = request.PlanRevision;
        entity.DeviceId = request.Binding.DeviceId;
        entity.ScanCode = request.Binding.Trigger.ScanCode;
        entity.IsExtended = request.Binding.Trigger.IsExtended;
        entity.PayloadJson = payload;
        entity.AssignmentRevision++;
        entity.LastOperationId = request.OperationId;
        entity.LastExpectedAssignmentRevision = request.ExpectedAssignmentRevision;
        entity.UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    private static AutomationPlanBindingWriteResult? EvaluateExisting(
        AutomationPlanBindingDraftEntity entity,
        AutomationPlanBindingWriteRequest request,
        string payload)
    {
        if (entity.LastOperationId == request.OperationId)
        {
            var exact = entity.PlanId == request.PlanId &&
                entity.PlanRevision == request.PlanRevision &&
                entity.LastExpectedAssignmentRevision == request.ExpectedAssignmentRevision &&
                string.Equals(entity.PayloadJson, payload, StringComparison.Ordinal);
            return new AutomationPlanBindingWriteResult(
                exact
                    ? AutomationPlanBindingWriteStatus.ExactReplay
                    : AutomationPlanBindingWriteStatus.Conflict,
                entity.AssignmentRevision);
        }

        return entity.AssignmentRevision != request.ExpectedAssignmentRevision
            ? new AutomationPlanBindingWriteResult(
                AutomationPlanBindingWriteStatus.StaleRevision,
                entity.AssignmentRevision)
            : null;
    }

    private static void ValidateRequest(AutomationPlanBindingWriteRequest request)
    {
        if (request.PlanId == Guid.Empty ||
            request.PlanRevision < 1 ||
            request.OperationId == Guid.Empty ||
            request.ExpectedAssignmentRevision < 0 ||
            request.Binding.Id == Guid.Empty)
        {
            throw new ArgumentException("Automation plan binding write request is invalid.", nameof(request));
        }
    }

    private static string SerializeBinding(KeyBinding binding)
    {
        ValidateCompiledBinding(binding);
        var payload = new BindingPayload(
            binding.DeviceId,
            new TriggerPayload(
                binding.Trigger.ScanCode,
                binding.Trigger.VirtualKey,
                binding.Trigger.IsExtended,
                binding.Trigger.Transition,
                binding.Trigger.Modifiers),
            ToActionPayload(binding.Action),
            binding.IsEnabled,
            binding.AllowRepeat);
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        if (json.Length is < 2 or > MaximumPayloadLength)
        {
            throw new InvalidDataException("Automation binding draft payload is outside the storage boundary.");
        }

        return json;
    }

    private static KeyBinding ValidateStoredEntity(AutomationPlanBindingDraftEntity entity)
    {
        try
        {
            if (entity.Id == Guid.Empty ||
                entity.SchemaVersion != CurrentSchemaVersion ||
                entity.PlanId == Guid.Empty ||
                entity.PlanRevision < 1 ||
                entity.DeviceId.Length is < 1 or > 128 ||
                entity.PayloadJson.Length is < 2 or > MaximumPayloadLength ||
                entity.AssignmentRevision < 1 ||
                entity.LastOperationId == Guid.Empty ||
                entity.LastExpectedAssignmentRevision < 0 ||
                entity.UpdatedAtUtc == default ||
                entity.UpdatedAtUtc.Offset != TimeSpan.Zero)
            {
                throw new InvalidDataException("Stored automation binding draft metadata is invalid.");
            }

            using var document = JsonDocument.Parse(
                entity.PayloadJson,
                new JsonDocumentOptions { MaxDepth = JsonOptions.MaxDepth });
            EnsureNoDuplicateProperties(document.RootElement);
            var payload = JsonSerializer.Deserialize<BindingPayload>(entity.PayloadJson, JsonOptions) ??
                throw new InvalidDataException("Stored automation binding draft payload is missing.");
            var binding = ToBinding(entity.Id, payload);
            if (!string.Equals(binding.DeviceId, entity.DeviceId, StringComparison.Ordinal) ||
                binding.Trigger.ScanCode != entity.ScanCode ||
                binding.Trigger.IsExtended != entity.IsExtended)
            {
                throw new InvalidDataException("Stored automation binding draft columns do not match its payload.");
            }

            return binding;
        }
        catch (Exception exception) when (exception is
            JsonException or ArgumentException or InvalidOperationException or NullReferenceException)
        {
            throw new InvalidDataException("Stored automation binding draft is invalid.", exception);
        }
    }

    private static KeyBinding ToBinding(Guid id, BindingPayload payload)
    {
        if (payload.Trigger is null || payload.Action is null)
        {
            throw new InvalidDataException("Stored automation binding draft payload is incomplete.");
        }

        var binding = new KeyBinding(
            id,
            payload.DeviceId!,
            new KeyTrigger(
                payload.Trigger.ScanCode,
                payload.Trigger.VirtualKey,
                payload.Trigger.IsExtended,
                payload.Trigger.Transition,
                payload.Trigger.Modifiers),
            FromActionPayload(payload.Action),
            payload.IsEnabled,
            payload.AllowRepeat);
        ValidateCompiledBinding(binding);
        return binding;
    }

    private static void ValidateCompiledBinding(KeyBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (binding.DeviceId.Length > 128 || binding.DeviceId.Any(char.IsControl) ||
            binding.Trigger.Transition != KeyTransition.Down ||
            binding.Trigger.Modifiers != KeyModifiers.None ||
            !binding.IsEnabled || binding.AllowRepeat)
        {
            throw new InvalidDataException("Binding is outside the approved-plan draft boundary.");
        }
    }

    private static ActionPayload ToActionPayload(BindingAction action) => action switch
    {
        LaunchApplicationAction launch when launch.Arguments.Count == 0 =>
            new ActionPayload(ActionKind.LaunchApplication, Value: launch.ExecutablePath),
        PlayAudioAction audio => new ActionPayload(ActionKind.PlayAudio, Value: audio.FilePath),
        PlayVideoAction video => new ActionPayload(ActionKind.PlayVideo, Value: video.MediaReferenceId),
        InsertTextAction text => new ActionPayload(
            ActionKind.InsertText,
            Value: text.Text,
            Flag: text.EraseTriggerCharacter),
        DelayAction delay => new ActionPayload(ActionKind.Delay, Number: delay.Milliseconds),
        WaitForMediaCompletionAction wait =>
            new ActionPayload(ActionKind.WaitForMediaCompletion, Number: wait.TimeoutMilliseconds),
        SequenceAction sequence => new ActionPayload(
            ActionKind.Sequence,
            Steps: sequence.Actions.Select(ToActionPayload).ToArray()),
        _ => throw new InvalidDataException("Binding action is not supported by the approved-plan draft schema."),
    };

    private static BindingAction FromActionPayload(ActionPayload payload) => payload.Kind switch
    {
        ActionKind.LaunchApplication => CreateLaunch(payload),
        ActionKind.PlayAudio => CreateAudio(payload),
        ActionKind.PlayVideo => CreateVideo(payload),
        ActionKind.InsertText when payload.Value is not null && payload.Number is null && payload.Steps is null =>
            new InsertTextAction(payload.Value, payload.Flag ?? false),
        ActionKind.Delay when payload.Number is not null && payload.Value is null &&
            payload.Flag is null && payload.Steps is null => new DelayAction(payload.Number.Value),
        ActionKind.WaitForMediaCompletion when payload.Number is not null && payload.Value is null &&
            payload.Flag is null && payload.Steps is null =>
            new WaitForMediaCompletionAction(payload.Number.Value),
        ActionKind.Sequence when payload.Steps is not null && payload.Value is null &&
            payload.Number is null && payload.Flag is null =>
            new SequenceAction(payload.Steps.Select(FromActionPayload)),
        _ => throw new InvalidDataException("Stored automation binding action is invalid."),
    };

    private static LaunchApplicationAction CreateLaunch(ActionPayload payload)
    {
        if (payload.Value is null || payload.Number is not null || payload.Flag is not null || payload.Steps is not null ||
            (!string.Equals(payload.Value, "notepad.exe", StringComparison.OrdinalIgnoreCase) &&
                !ApprovedExecutablePolicy.TryNormalize(payload.Value, out _)))
        {
            throw new InvalidDataException("Stored launch action is invalid.");
        }

        return new LaunchApplicationAction(payload.Value);
    }

    private static PlayAudioAction CreateAudio(ActionPayload payload)
    {
        if (payload.Value is null || payload.Number is not null || payload.Flag is not null || payload.Steps is not null ||
            !ApprovedAudioFilePolicy.TryNormalize(payload.Value, out var normalized))
        {
            throw new InvalidDataException("Stored audio action is invalid.");
        }

        return new PlayAudioAction(normalized);
    }

    private static PlayVideoAction CreateVideo(ActionPayload payload)
    {
        if (payload.Value is null || payload.Number is not null || payload.Flag is not null || payload.Steps is not null ||
            !IsOpaqueVideoReference(payload.Value))
        {
            throw new InvalidDataException("Stored video action is invalid.");
        }

        return new PlayVideoAction(payload.Value);
    }

    private static bool IsOpaqueVideoReference(string value)
    {
        if (value.Length != 36 || !value.StartsWith("vid_", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in value.AsSpan(4))
        {
            if (character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }

    private static void EnsureNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new InvalidDataException("Stored automation binding JSON contains duplicate properties.");
                }

                EnsureNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                EnsureNoDuplicateProperties(item);
            }
        }
    }

    private enum ActionKind
    {
        LaunchApplication = 0,
        PlayAudio = 1,
        PlayVideo = 2,
        InsertText = 3,
        Delay = 4,
        WaitForMediaCompletion = 5,
        Sequence = 6,
    }

    private sealed record BindingPayload(
        string? DeviceId,
        TriggerPayload? Trigger,
        ActionPayload? Action,
        bool IsEnabled,
        bool AllowRepeat);

    private sealed record TriggerPayload(
        ushort ScanCode,
        ushort VirtualKey,
        bool IsExtended,
        KeyTransition Transition,
        KeyModifiers Modifiers);

    private sealed record ActionPayload(
        ActionKind Kind,
        string? Value = null,
        int? Number = null,
        bool? Flag = null,
        ActionPayload[]? Steps = null);
}
