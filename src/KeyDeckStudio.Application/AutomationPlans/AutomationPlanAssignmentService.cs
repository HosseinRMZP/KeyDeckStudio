namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Revalidates and compiles one stored approved plan before an inert binding write.</summary>
public sealed class AutomationPlanAssignmentService(
    IAutomationPlanRepository planRepository,
    IAutomationResourceResolver resourceResolver,
    IAutomationPlanBindingWriter bindingWriter)
{
    /// <summary>Assigns the reviewed physical trigger in an existing approved plan.</summary>
    public async Task<AutomationPlanAssignmentResult> AssignAsync(
        AutomationPlanAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        cancellationToken.ThrowIfCancellationRequested();

        var stored = await planRepository.GetAsync(request.PlanId, cancellationToken)
            .ConfigureAwait(false);
        if (stored is null)
        {
            return new AutomationPlanAssignmentResult(AutomationPlanAssignmentStatus.PlanNotFound);
        }

        if (stored.Revision != request.ExpectedPlanRevision)
        {
            return new AutomationPlanAssignmentResult(
                AutomationPlanAssignmentStatus.PlanRevisionConflict);
        }

        if (!ApprovedAutomationPlanValidator.Validate(stored.Plan).IsReadyToSave)
        {
            return new AutomationPlanAssignmentResult(AutomationPlanAssignmentStatus.InvalidPlan);
        }

        var compiled = await ApprovedAutomationPlanCompiler.CompileAsync(
            stored.Plan,
            request.BindingId,
            resourceResolver,
            cancellationToken).ConfigureAwait(false);
        if (!compiled.IsCompiled || compiled.Binding is null)
        {
            return new AutomationPlanAssignmentResult(MapCompileFailure(compiled.Status));
        }

        var write = await bindingWriter.WriteAsync(
            new AutomationPlanBindingWriteRequest(
                stored.Plan.PlanId,
                stored.Revision,
                compiled.Binding,
                request.OperationId,
                request.ExpectedAssignmentRevision),
            cancellationToken).ConfigureAwait(false);
        return write.Status switch
        {
            AutomationPlanBindingWriteStatus.Applied => new AutomationPlanAssignmentResult(
                AutomationPlanAssignmentStatus.Assigned,
                write.AssignmentRevision,
                compiled.Binding.Id),
            AutomationPlanBindingWriteStatus.ExactReplay => new AutomationPlanAssignmentResult(
                AutomationPlanAssignmentStatus.ExactReplay,
                write.AssignmentRevision,
                compiled.Binding.Id),
            AutomationPlanBindingWriteStatus.StaleRevision => new AutomationPlanAssignmentResult(
                AutomationPlanAssignmentStatus.AssignmentRevisionConflict),
            _ => new AutomationPlanAssignmentResult(AutomationPlanAssignmentStatus.AssignmentConflict),
        };
    }

    private static void ValidateRequest(AutomationPlanAssignmentRequest request)
    {
        if (request.PlanId == Guid.Empty ||
            request.BindingId == Guid.Empty ||
            request.OperationId == Guid.Empty ||
            request.ExpectedPlanRevision < 1 ||
            request.ExpectedAssignmentRevision < 0)
        {
            throw new ArgumentException("Automation plan assignment request is invalid.", nameof(request));
        }
    }

    private static AutomationPlanAssignmentStatus MapCompileFailure(AutomationPlanCompileStatus status) =>
        status switch
        {
            AutomationPlanCompileStatus.InvalidPlan => AutomationPlanAssignmentStatus.InvalidPlan,
            AutomationPlanCompileStatus.UnsupportedTrigger => AutomationPlanAssignmentStatus.UnsupportedTrigger,
            AutomationPlanCompileStatus.UnsupportedAction => AutomationPlanAssignmentStatus.UnsupportedAction,
            AutomationPlanCompileStatus.ResourceUnavailable => AutomationPlanAssignmentStatus.ResourceUnavailable,
            AutomationPlanCompileStatus.ResourceInvalid => AutomationPlanAssignmentStatus.ResourceInvalid,
            _ => AutomationPlanAssignmentStatus.UnsupportedSequence,
        };
}

/// <summary>One plan-to-key assignment request.</summary>
public sealed record AutomationPlanAssignmentRequest(
    Guid PlanId,
    int ExpectedPlanRevision,
    Guid BindingId,
    Guid OperationId,
    int ExpectedAssignmentRevision);

/// <summary>Closed assignment outcomes.</summary>
public enum AutomationPlanAssignmentStatus
{
    /// <summary>A new inert assignment revision was stored.</summary>
    Assigned = 0,

    /// <summary>The exact assignment operation was already stored.</summary>
    ExactReplay = 1,

    /// <summary>The approved plan does not exist.</summary>
    PlanNotFound = 2,

    /// <summary>The caller reviewed an older or future plan revision.</summary>
    PlanRevisionConflict = 3,

    /// <summary>The stored approved plan failed trust-boundary validation.</summary>
    InvalidPlan = 4,

    /// <summary>The reviewed trigger is not supported by this compiler.</summary>
    UnsupportedTrigger = 5,

    /// <summary>One reviewed action is not supported by this compiler.</summary>
    UnsupportedAction = 6,

    /// <summary>An opaque resource is missing, stale or of another kind.</summary>
    ResourceUnavailable = 7,

    /// <summary>A resolved resource failed the existing path policy.</summary>
    ResourceInvalid = 8,

    /// <summary>The plan cannot fit the current bounded flat sequence.</summary>
    UnsupportedSequence = 9,

    /// <summary>The expected assignment revision was stale or future.</summary>
    AssignmentRevisionConflict = 10,

    /// <summary>An assignment identity or operation was reused with different content.</summary>
    AssignmentConflict = 11,
}

/// <summary>Assignment result containing only inert binding identity and revision metadata.</summary>
public sealed record AutomationPlanAssignmentResult(
    AutomationPlanAssignmentStatus Status,
    int? AssignmentRevision = null,
    Guid? BindingId = null);
