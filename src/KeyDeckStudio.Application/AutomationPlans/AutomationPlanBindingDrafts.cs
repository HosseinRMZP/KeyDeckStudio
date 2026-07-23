using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Strict read boundary for inert approved-plan binding drafts.</summary>
public interface IAutomationPlanBindingDraftReader
{
    /// <summary>Loads one validated draft by binding identity.</summary>
    Task<StoredAutomationPlanBindingDraft?> GetAsync(
        Guid bindingId,
        CancellationToken cancellationToken);
}

/// <summary>Validated inert assignment state; it is not a live executable binding.</summary>
public sealed record StoredAutomationPlanBindingDraft(
    Guid PlanId,
    int PlanRevision,
    KeyBinding Binding,
    int AssignmentRevision,
    DateTimeOffset UpdatedAtUtc);

/// <summary>Compatibility of a validated draft with reviewed runtime boundaries.</summary>
public enum AutomationPlanBindingCompatibility
{
    /// <summary>The current Phase 1 persistence and protocol can represent the binding.</summary>
    LivePhase1Compatible = 0,

    /// <summary>The binding is valid but contains controlled media completion shapes not in protocol v9.</summary>
    RequiresLocalMediaRuntimeUpgrade = 1,

    /// <summary>The binding shape cannot be promoted by a known runtime boundary.</summary>
    Unsupported = 2,
}

/// <summary>Pure fail-closed compatibility classification for inert drafts.</summary>
public static class AutomationPlanBindingCompatibilityPolicy
{
    /// <summary>Classifies a validated binding without persisting or executing it.</summary>
    public static AutomationPlanBindingCompatibility Classify(KeyBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        return binding.Action switch
        {
            LaunchApplicationAction or PlayAudioAction or InsertTextAction or OpenWebsiteAction =>
                AutomationPlanBindingCompatibility.LivePhase1Compatible,
            PlayVideoAction => AutomationPlanBindingCompatibility.RequiresLocalMediaRuntimeUpgrade,
            SequenceAction sequence => ClassifySequence(sequence),
            _ => AutomationPlanBindingCompatibility.Unsupported,
        };
    }

    private static AutomationPlanBindingCompatibility ClassifySequence(SequenceAction sequence)
    {
        var requiresUpgrade = false;
        foreach (var action in sequence.Actions)
        {
            switch (action)
            {
                case LaunchApplicationAction:
                case PlayAudioAction:
                case InsertTextAction:
                case DelayAction:
                    break;
                case PlayVideoAction:
                case WaitForMediaCompletionAction:
                    requiresUpgrade = true;
                    break;
                default:
                    return AutomationPlanBindingCompatibility.Unsupported;
            }
        }

        return requiresUpgrade
            ? AutomationPlanBindingCompatibility.RequiresLocalMediaRuntimeUpgrade
            : AutomationPlanBindingCompatibility.LivePhase1Compatible;
    }
}
