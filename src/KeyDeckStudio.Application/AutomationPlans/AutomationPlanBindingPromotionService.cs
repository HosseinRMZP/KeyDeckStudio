using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Explicit live-write seam used only after a draft passes promotion review.</summary>
public interface IAutomationPlanLiveBindingWriter
{
    /// <summary>Writes one revalidated compatible binding without executing it.</summary>
    Task<AutomationPlanLiveBindingWriteResult> WriteAsync(
        KeyBinding binding,
        Guid operationId,
        CancellationToken cancellationToken);
}

/// <summary>Closed live-binding writer outcomes.</summary>
public enum AutomationPlanLiveBindingWriteStatus
{
    /// <summary>The compatible binding was persisted.</summary>
    Applied = 0,

    /// <summary>The exact operation was already persisted.</summary>
    ExactReplay = 1,

    /// <summary>The operation or binding identity conflicts with current state.</summary>
    Conflict = 2,

    /// <summary>The live writer rejected the binding without a write.</summary>
    Rejected = 3,
}

/// <summary>Result from the reviewed live-binding write seam.</summary>
public sealed record AutomationPlanLiveBindingWriteResult(AutomationPlanLiveBindingWriteStatus Status);

/// <summary>Revalidates one exact inert draft before delegating a compatible live write.</summary>
public sealed class AutomationPlanBindingPromotionService(
    IAutomationPlanBindingDraftReader draftReader,
    IAutomationPlanRepository planRepository,
    IAutomationResourceResolver resourceResolver,
    IAutomationPlanLiveBindingWriter liveWriter)
{
    /// <summary>Promotes only an exact, current, Phase 1-compatible draft.</summary>
    public async Task<AutomationPlanBindingPromotionResult> PromoteAsync(
        AutomationPlanBindingPromotionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        cancellationToken.ThrowIfCancellationRequested();

        var draft = await draftReader.GetAsync(request.BindingId, cancellationToken).ConfigureAwait(false);
        if (draft is null)
        {
            return new AutomationPlanBindingPromotionResult(
                AutomationPlanBindingPromotionStatus.DraftNotFound);
        }

        if (draft.AssignmentRevision != request.ExpectedAssignmentRevision)
        {
            return new AutomationPlanBindingPromotionResult(
                AutomationPlanBindingPromotionStatus.DraftRevisionConflict);
        }

        if (draft.PlanRevision != request.ExpectedPlanRevision)
        {
            return new AutomationPlanBindingPromotionResult(
                AutomationPlanBindingPromotionStatus.PlanRevisionConflict);
        }

        var storedPlan = await planRepository.GetAsync(draft.PlanId, cancellationToken).ConfigureAwait(false);
        if (storedPlan is null)
        {
            return new AutomationPlanBindingPromotionResult(
                AutomationPlanBindingPromotionStatus.PlanNotFound);
        }

        if (storedPlan.Revision != request.ExpectedPlanRevision ||
            storedPlan.Plan.PlanId != draft.PlanId)
        {
            return new AutomationPlanBindingPromotionResult(
                AutomationPlanBindingPromotionStatus.PlanRevisionConflict);
        }

        var compiled = await ApprovedAutomationPlanCompiler.CompileAsync(
            storedPlan.Plan,
            request.BindingId,
            resourceResolver,
            cancellationToken).ConfigureAwait(false);
        if (!compiled.IsCompiled || compiled.Binding is null ||
            !BindingsEqual(compiled.Binding, draft.Binding))
        {
            return new AutomationPlanBindingPromotionResult(
                AutomationPlanBindingPromotionStatus.DraftPlanMismatch);
        }

        var compatibility = AutomationPlanBindingCompatibilityPolicy.Classify(draft.Binding);
        if (compatibility != AutomationPlanBindingCompatibility.LivePhase1Compatible)
        {
            return new AutomationPlanBindingPromotionResult(
                compatibility == AutomationPlanBindingCompatibility.RequiresLocalMediaRuntimeUpgrade
                    ? AutomationPlanBindingPromotionStatus.RequiresRuntimeUpgrade
                    : AutomationPlanBindingPromotionStatus.UnsupportedBinding);
        }

        var write = await liveWriter.WriteAsync(
            draft.Binding,
            request.OperationId,
            cancellationToken).ConfigureAwait(false);
        return new AutomationPlanBindingPromotionResult(write.Status switch
        {
            AutomationPlanLiveBindingWriteStatus.Applied => AutomationPlanBindingPromotionStatus.Promoted,
            AutomationPlanLiveBindingWriteStatus.ExactReplay => AutomationPlanBindingPromotionStatus.ExactReplay,
            AutomationPlanLiveBindingWriteStatus.Conflict => AutomationPlanBindingPromotionStatus.LiveWriteConflict,
            _ => AutomationPlanBindingPromotionStatus.LiveWriteRejected,
        });
    }

    private static void ValidateRequest(AutomationPlanBindingPromotionRequest request)
    {
        if (request.BindingId == Guid.Empty || request.OperationId == Guid.Empty ||
            request.ExpectedAssignmentRevision < 1 || request.ExpectedPlanRevision < 1)
        {
            throw new ArgumentException("Automation binding promotion request is invalid.", nameof(request));
        }
    }

    private static bool BindingsEqual(KeyBinding left, KeyBinding right) =>
        left.Id == right.Id &&
        string.Equals(left.DeviceId, right.DeviceId, StringComparison.Ordinal) &&
        left.Trigger == right.Trigger &&
        left.IsEnabled == right.IsEnabled &&
        left.AllowRepeat == right.AllowRepeat &&
        ActionsEqual(left.Action, right.Action);

    private static bool ActionsEqual(BindingAction left, BindingAction right) => (left, right) switch
    {
        (LaunchApplicationAction a, LaunchApplicationAction b) =>
            string.Equals(a.ExecutablePath, b.ExecutablePath, StringComparison.OrdinalIgnoreCase) &&
            a.Arguments.SequenceEqual(b.Arguments, StringComparer.Ordinal),
        (PlayAudioAction a, PlayAudioAction b) =>
            string.Equals(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase),
        (PlayVideoAction a, PlayVideoAction b) =>
            string.Equals(a.MediaReferenceId, b.MediaReferenceId, StringComparison.Ordinal),
        (InsertTextAction a, InsertTextAction b) =>
            string.Equals(a.Text, b.Text, StringComparison.Ordinal) &&
            a.EraseTriggerCharacter == b.EraseTriggerCharacter,
        (DelayAction a, DelayAction b) => a.Milliseconds == b.Milliseconds,
        (WaitForMediaCompletionAction a, WaitForMediaCompletionAction b) =>
            a.TimeoutMilliseconds == b.TimeoutMilliseconds,
        (SequenceAction a, SequenceAction b) =>
            a.Actions.Count == b.Actions.Count &&
            a.Actions.Zip(b.Actions).All(pair => ActionsEqual(pair.First, pair.Second)),
        _ => false,
    };
}

/// <summary>Exact reviewed promotion request.</summary>
public sealed record AutomationPlanBindingPromotionRequest(
    Guid BindingId,
    int ExpectedAssignmentRevision,
    int ExpectedPlanRevision,
    Guid OperationId);

/// <summary>Closed promotion outcomes.</summary>
public enum AutomationPlanBindingPromotionStatus
{
    /// <summary>The compatible binding was written.</summary>
    Promoted = 0,

    /// <summary>The exact promotion operation had already completed.</summary>
    ExactReplay = 1,

    /// <summary>The requested inert draft does not exist.</summary>
    DraftNotFound = 2,

    /// <summary>The reviewed draft revision changed.</summary>
    DraftRevisionConflict = 3,

    /// <summary>The approved plan referenced by the draft does not exist.</summary>
    PlanNotFound = 4,

    /// <summary>The reviewed approved-plan revision changed.</summary>
    PlanRevisionConflict = 5,

    /// <summary>Fresh compilation no longer exactly matches the stored draft.</summary>
    DraftPlanMismatch = 6,

    /// <summary>The valid draft requires a newer local-media runtime/protocol.</summary>
    RequiresRuntimeUpgrade = 7,

    /// <summary>The binding shape has no reviewed live runtime representation.</summary>
    UnsupportedBinding = 8,

    /// <summary>The live writer reported an optimistic conflict.</summary>
    LiveWriteConflict = 9,

    /// <summary>The live writer rejected the compatible binding.</summary>
    LiveWriteRejected = 10,
}

/// <summary>Promotion result containing no executable side effect or provider data.</summary>
public sealed record AutomationPlanBindingPromotionResult(AutomationPlanBindingPromotionStatus Status);
