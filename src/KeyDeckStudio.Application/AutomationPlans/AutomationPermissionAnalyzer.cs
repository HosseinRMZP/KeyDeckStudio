using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Derives explicit permissions from typed steps without side effects.</summary>
public static class AutomationPermissionAnalyzer
{
    /// <summary>Returns the stable distinct permission set required by the steps.</summary>
    public static IReadOnlyList<AutomationPermissionRequirement> Analyze(IEnumerable<AutomationPlanStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return steps
            .SelectMany(GetPermissions)
            .Distinct()
            .OrderBy(permission => permission)
            .ToArray();
    }

    private static IEnumerable<AutomationPermissionRequirement> GetPermissions(AutomationPlanStep? step) =>
        step?.ActionType switch
        {
            AutomationPlanActionType.OpenNotepad or AutomationPlanActionType.OpenApplication =>
                [AutomationPermissionRequirement.LaunchApplication],
            AutomationPlanActionType.PlayAudio => [AutomationPermissionRequirement.ReadLocalAudio],
            AutomationPlanActionType.PlayVideo => [AutomationPermissionRequirement.ReadLocalVideo],
            AutomationPlanActionType.InsertText => [AutomationPermissionRequirement.InsertForegroundText],
            _ => [],
        };
}
