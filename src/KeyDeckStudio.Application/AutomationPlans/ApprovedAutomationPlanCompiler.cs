using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Compiles approved typed data into existing allowlisted Phase 1 actions without executing it.</summary>
public static class ApprovedAutomationPlanCompiler
{
    /// <summary>Compiles one valid plan into an inert device-scoped key binding.</summary>
    public static async Task<AutomationPlanCompileResult> CompileAsync(
        ApprovedAutomationPlan plan,
        Guid bindingId,
        IAutomationResourceResolver resourceResolver,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(resourceResolver);
        if (bindingId == Guid.Empty)
        {
            throw new ArgumentException("A binding ID is required.", nameof(bindingId));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!ApprovedAutomationPlanValidator.Validate(plan).IsReadyToSave)
        {
            return new AutomationPlanCompileResult(AutomationPlanCompileStatus.InvalidPlan);
        }

        if (plan.Trigger.Kind != AutomationPlanTriggerKind.Press ||
            plan.Trigger.DeviceId is null ||
            plan.Trigger.ScanCode is not { } scanCode ||
            plan.Trigger.VirtualKey is not { } virtualKey ||
            plan.Trigger.IsExtended is not { } isExtended)
        {
            return new AutomationPlanCompileResult(AutomationPlanCompileStatus.UnsupportedTrigger);
        }

        var actions = new List<BindingAction>(plan.Steps.Count);
        foreach (var step in plan.Steps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var action = await CompileStepAsync(step, virtualKey, resourceResolver, cancellationToken)
                .ConfigureAwait(false);
            if (action.Action is null)
            {
                return new AutomationPlanCompileResult(action.Status);
            }

            actions.Add(action.Action);
        }

        try
        {
            var compiledAction = actions.Count == 1
                ? actions[0]
                : new SequenceAction(actions);
            return new AutomationPlanCompileResult(
                AutomationPlanCompileStatus.Compiled,
                new KeyBinding(
                    bindingId,
                    plan.Trigger.DeviceId,
                    new KeyTrigger(
                        scanCode,
                        virtualKey,
                        isExtended,
                        KeyTransition.Down,
                        KeyModifiers.None),
                    compiledAction));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return new AutomationPlanCompileResult(AutomationPlanCompileStatus.UnsupportedSequence);
        }
    }

    private static async Task<CompiledStep> CompileStepAsync(
        ApprovedAutomationPlanStep step,
        ushort triggerVirtualKey,
        IAutomationResourceResolver resourceResolver,
        CancellationToken cancellationToken)
    {
        switch (step.ActionType)
        {
            case AutomationPlanActionType.OpenNotepad:
                return new CompiledStep(
                    AutomationPlanCompileStatus.Compiled,
                    LaunchApplicationAction.CreateNotepad());
            case AutomationPlanActionType.InsertText:
                return new CompiledStep(
                    AutomationPlanCompileStatus.Compiled,
                    new InsertTextAction(
                        step.TextValue!,
                        InsertTextAction.IsCharacterProducingVirtualKey(triggerVirtualKey)));
            case AutomationPlanActionType.OpenApplication:
                return await ResolveApplicationAsync(
                    step.ApplicationReferenceId!,
                    resourceResolver,
                    cancellationToken).ConfigureAwait(false);
            case AutomationPlanActionType.PlayAudio:
                return await ResolveAudioAsync(
                    step.MediaReferenceId!,
                    resourceResolver,
                    cancellationToken).ConfigureAwait(false);
            case AutomationPlanActionType.PlayVideo:
                return await ResolveVideoAsync(
                    step.MediaReferenceId!,
                    resourceResolver,
                    cancellationToken).ConfigureAwait(false);
            case AutomationPlanActionType.WaitForMediaCompletion:
                return new CompiledStep(
                    AutomationPlanCompileStatus.Compiled,
                    new WaitForMediaCompletionAction(step.TimeoutMilliseconds));
            default:
                return new CompiledStep(AutomationPlanCompileStatus.UnsupportedAction);
        }
    }

    private static async Task<CompiledStep> ResolveApplicationAsync(
        string referenceId,
        IAutomationResourceResolver resolver,
        CancellationToken cancellationToken)
    {
        var resolution = await resolver.ResolveAsync(
            referenceId,
            AutomationResourceKind.Application,
            cancellationToken).ConfigureAwait(false);
        if (!IsResolved(resolution, AutomationResourceKind.Application))
        {
            return new CompiledStep(AutomationPlanCompileStatus.ResourceUnavailable);
        }

        return ApprovedExecutablePolicy.TryNormalize(resolution.LocalPath, out var normalizedPath)
            ? new CompiledStep(
                AutomationPlanCompileStatus.Compiled,
                new LaunchApplicationAction(normalizedPath))
            : new CompiledStep(AutomationPlanCompileStatus.ResourceInvalid);
    }

    private static async Task<CompiledStep> ResolveAudioAsync(
        string referenceId,
        IAutomationResourceResolver resolver,
        CancellationToken cancellationToken)
    {
        var resolution = await resolver.ResolveAsync(
            referenceId,
            AutomationResourceKind.Audio,
            cancellationToken).ConfigureAwait(false);
        if (!IsResolved(resolution, AutomationResourceKind.Audio))
        {
            return new CompiledStep(AutomationPlanCompileStatus.ResourceUnavailable);
        }

        return ApprovedAudioFilePolicy.TryNormalize(resolution.LocalPath, out var normalizedPath)
            ? new CompiledStep(
                AutomationPlanCompileStatus.Compiled,
                new PlayAudioAction(normalizedPath))
            : new CompiledStep(AutomationPlanCompileStatus.ResourceInvalid);
    }

    private static async Task<CompiledStep> ResolveVideoAsync(
        string referenceId,
        IAutomationResourceResolver resolver,
        CancellationToken cancellationToken)
    {
        var resolution = await resolver.ResolveAsync(
            referenceId,
            AutomationResourceKind.Video,
            cancellationToken).ConfigureAwait(false);
        if (!IsResolved(resolution, AutomationResourceKind.Video))
        {
            return new CompiledStep(AutomationPlanCompileStatus.ResourceUnavailable);
        }

        return ApprovedVideoFilePolicy.TryNormalize(resolution.LocalPath, out _)
            ? new CompiledStep(
                AutomationPlanCompileStatus.Compiled,
                new PlayVideoAction(referenceId))
            : new CompiledStep(AutomationPlanCompileStatus.ResourceInvalid);
    }

    private static bool IsResolved(
        AutomationResourceResolution? resolution,
        AutomationResourceKind expectedKind) =>
        resolution is
        {
            Status: AutomationResourceResolutionStatus.Resolved,
            LocalPath: not null,
        } && resolution.Kind == expectedKind;

    private sealed record CompiledStep(
        AutomationPlanCompileStatus Status,
        BindingAction? Action = null);
}

/// <summary>Closed compiler outcomes that never contain resource paths.</summary>
public enum AutomationPlanCompileStatus
{
    /// <summary>A safe inert binding was created.</summary>
    Compiled = 0,

    /// <summary>The approved plan failed boundary revalidation.</summary>
    InvalidPlan = 1,

    /// <summary>The trigger is not supported by this compiler version.</summary>
    UnsupportedTrigger = 2,

    /// <summary>A step action is not supported by this compiler version.</summary>
    UnsupportedAction = 3,

    /// <summary>An opaque local resource is missing, stale, or of another kind.</summary>
    ResourceUnavailable = 4,

    /// <summary>A resolved local path failed the existing allowlist policy.</summary>
    ResourceInvalid = 5,

    /// <summary>The step order cannot be represented by the current flat sequence action.</summary>
    UnsupportedSequence = 6,
}

/// <summary>Compiler result containing a binding only on success.</summary>
public sealed record AutomationPlanCompileResult(
    AutomationPlanCompileStatus Status,
    KeyBinding? Binding = null)
{
    /// <summary>Gets whether compilation created a safe inert binding.</summary>
    public bool IsCompiled => Status == AutomationPlanCompileStatus.Compiled && Binding is not null;
}
