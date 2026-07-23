using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Persists approved automation plans without registering them for execution.</summary>
public sealed class AutomationPlanRepository(IDbContextFactory<KeyDeckDbContext> contextFactory)
    : IAutomationPlanRepository
{
    internal const int CurrentSchemaVersion = 1;
    internal const int MaximumPayloadLength = 32_768;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 16,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <inheritdoc />
    public async Task<AutomationPlanWriteDecision> SaveAsync(
        AutomationPlanWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Serialize(request.Plan);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var entity = await context.AutomationPlans
            .SingleOrDefaultAsync(candidate => candidate.Id == request.Plan.PlanId, cancellationToken)
            .ConfigureAwait(false);
        var current = entity is null ? null : ToStored(entity);
        var decision = AutomationPlanWriteTransition.Evaluate(current, request);
        if (decision.Status != AutomationPlanWriteStatus.Applied || decision.StoredPlan is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return decision;
        }

        if (entity is null)
        {
            context.AutomationPlans.Add(ToEntity(decision.StoredPlan));
        }
        else
        {
            Apply(entity, decision.StoredPlan);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return decision;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateLatestAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (
            entity is null && exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateLatestAsync(request, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<StoredAutomationPlan?> GetAsync(Guid planId, CancellationToken cancellationToken)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException("A plan ID is required.", nameof(planId));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await context.AutomationPlans
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == planId, cancellationToken)
            .ConfigureAwait(false);
        return entity is null ? null : ToStored(entity);
    }

    private async Task<AutomationPlanWriteDecision> ReevaluateLatestAsync(
        AutomationPlanWriteRequest request,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await context.AutomationPlans
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == request.Plan.PlanId, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            throw new InvalidOperationException("The automation plan write failed without a competing row.");
        }

        return AutomationPlanWriteTransition.Evaluate(ToStored(entity), request);
    }

    private static AutomationPlanEntity ToEntity(StoredAutomationPlan stored) => new()
    {
        Id = stored.Plan.PlanId,
        SchemaVersion = CurrentSchemaVersion,
        PayloadJson = Serialize(stored.Plan),
        Revision = stored.Revision,
        LastOperationId = stored.LastOperationId,
        LastExpectedRevision = stored.LastExpectedRevision,
        UpdatedAtUtc = stored.UpdatedAtUtc,
    };

    private static void Apply(AutomationPlanEntity entity, StoredAutomationPlan stored)
    {
        entity.SchemaVersion = CurrentSchemaVersion;
        entity.PayloadJson = Serialize(stored.Plan);
        entity.Revision = stored.Revision;
        entity.LastOperationId = stored.LastOperationId;
        entity.LastExpectedRevision = stored.LastExpectedRevision;
        entity.UpdatedAtUtc = stored.UpdatedAtUtc;
    }

    private static string Serialize(ApprovedAutomationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!ApprovedAutomationPlanValidator.Validate(plan).IsReadyToSave)
        {
            throw new ArgumentException("The approved automation plan is invalid.", nameof(plan));
        }

        var payload = new PlanPayload(
            plan.SourceProposalId,
            new TriggerPayload(
                plan.Trigger.Kind,
                plan.Trigger.DeviceId,
                plan.Trigger.ScanCode,
                plan.Trigger.VirtualKey,
                plan.Trigger.IsExtended,
                plan.Trigger.ApplicationReferenceId),
            plan.Steps.Select(step => new StepPayload(
                step.StepId,
                step.ActionType,
                step.RunMode,
                step.TimeoutMilliseconds,
                step.DependsOn.ToArray(),
                step.TextValue,
                step.ApplicationReferenceId,
                step.MediaReferenceId)).ToArray(),
            plan.ExecutionPolicy,
            plan.RequiredPermissions.ToArray(),
            plan.Warnings.ToArray(),
            plan.ApprovedAtUtc);
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        if (json.Length is < 2 or > MaximumPayloadLength)
        {
            throw new InvalidDataException("The approved automation plan payload is outside the storage boundary.");
        }

        return json;
    }

    private static StoredAutomationPlan ToStored(AutomationPlanEntity entity)
    {
        try
        {
            if (entity.SchemaVersion != CurrentSchemaVersion ||
                entity.PayloadJson.Length is < 2 or > MaximumPayloadLength ||
                entity.Revision <= 0 ||
                entity.LastOperationId == Guid.Empty ||
                entity.LastExpectedRevision < 0 ||
                entity.UpdatedAtUtc.Offset != TimeSpan.Zero)
            {
                throw new InvalidDataException("Stored automation plan metadata is invalid.");
            }

            using var document = JsonDocument.Parse(
                entity.PayloadJson,
                new JsonDocumentOptions { MaxDepth = JsonOptions.MaxDepth });
            EnsureNoDuplicateProperties(document.RootElement);
            var payload = JsonSerializer.Deserialize<PlanPayload>(entity.PayloadJson, JsonOptions) ??
                throw new InvalidDataException("Stored automation plan payload is missing.");
            if (payload.Trigger is null ||
                payload.Steps is null || payload.Steps.Any(step => step is null || step.DependsOn is null) ||
                payload.RequiredPermissions is null ||
                payload.Warnings is null)
            {
                throw new InvalidDataException("Stored automation plan payload is incomplete.");
            }

            var plan = new ApprovedAutomationPlan(
                entity.Id,
                payload.SourceProposalId,
                new ApprovedAutomationPlanTrigger(
                    payload.Trigger.Kind,
                    payload.Trigger.DeviceId,
                    payload.Trigger.ScanCode,
                    payload.Trigger.VirtualKey,
                    payload.Trigger.IsExtended,
                    payload.Trigger.ApplicationReferenceId),
                payload.Steps.Select(step => new ApprovedAutomationPlanStep(
                    step.StepId,
                    step.ActionType,
                    step.RunMode,
                    step.TimeoutMilliseconds,
                    step.DependsOn!,
                    step.TextValue,
                    step.ApplicationReferenceId,
                    step.MediaReferenceId)),
                payload.ExecutionPolicy,
                payload.RequiredPermissions,
                payload.Warnings,
                payload.ApprovedAtUtc);
            if (!ApprovedAutomationPlanValidator.Validate(plan).IsReadyToSave)
            {
                throw new InvalidDataException("Stored automation plan failed domain validation.");
            }

            return new StoredAutomationPlan(
                plan,
                entity.Revision,
                entity.LastOperationId,
                entity.LastExpectedRevision,
                entity.UpdatedAtUtc);
        }
        catch (Exception exception) when (exception is
            JsonException or
            ArgumentException or
            InvalidOperationException or
            NullReferenceException)
        {
            throw new InvalidDataException("Stored automation plan data is invalid.", exception);
        }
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
                    throw new InvalidDataException("Stored automation plan JSON contains duplicate properties.");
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

    private sealed record PlanPayload(
        Guid SourceProposalId,
        TriggerPayload? Trigger,
        StepPayload[]? Steps,
        AutomationExecutionPolicy ExecutionPolicy,
        AutomationPermissionRequirement[]? RequiredPermissions,
        AutomationPlanWarning[]? Warnings,
        DateTimeOffset ApprovedAtUtc);

    private sealed record TriggerPayload(
        AutomationPlanTriggerKind Kind,
        string? DeviceId,
        ushort? ScanCode,
        ushort? VirtualKey,
        bool? IsExtended,
        string? ApplicationReferenceId);

    private sealed record StepPayload(
        Guid StepId,
        AutomationPlanActionType ActionType,
        AutomationPlanRunMode RunMode,
        int TimeoutMilliseconds,
        Guid[]? DependsOn,
        string? TextValue,
        string? ApplicationReferenceId,
        string? MediaReferenceId);
}
