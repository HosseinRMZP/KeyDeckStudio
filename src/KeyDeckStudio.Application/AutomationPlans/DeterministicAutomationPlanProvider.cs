using KeyDeckStudio.Application.SmartActions;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Adapts the existing local parser into the proposal-only provider boundary.</summary>
public sealed class DeterministicAutomationPlanProvider : IAutomationPlanProvider
{
    /// <inheritdoc />
    public Task<AutomationPlanProposal> CreateProposalAsync(
        AutomationIntentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var parseResult = DeterministicSmartActionParser.Parse(request.UserText);
        var steps = CreateSteps(parseResult.Proposal, request);
        var missingInformation = GetMissingInformation(parseResult, request, steps);
        var trigger = request.SelectedKey is { } key
            ? new AutomationTriggerProposal(
                AutomationPlanTriggerKind.Press,
                key.DeviceId,
                key.ScanCode,
                key.VirtualKey,
                key.IsExtended)
            : null;
        var proposal = new AutomationPlanProposal(
            Guid.NewGuid(),
            request.UserText,
            DetectLanguage(request.UserText),
            trigger,
            steps,
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            AutomationPermissionAnalyzer.Analyze(steps),
            missingInformation,
            trigger is null ? [] : [AutomationPlanWarning.ForegroundKeyNotSuppressed],
            GetConfidence(parseResult, trigger, missingInformation),
            CreateSummary(parseResult.Proposal, missingInformation));
        return Task.FromResult(proposal);
    }

    private static IReadOnlyList<AutomationPlanStep> CreateSteps(
        SmartActionProposal? smartProposal,
        AutomationIntentRequest request)
    {
        if (smartProposal is null)
        {
            return [];
        }

        var stepId = Guid.NewGuid();
        return smartProposal.Kind switch
        {
            SmartActionProposalKind.Notepad =>
                [new AutomationPlanStep(stepId, AutomationPlanActionType.OpenNotepad)],
            SmartActionProposalKind.Application =>
                [new AutomationPlanStep(stepId, AutomationPlanActionType.OpenApplication)],
            SmartActionProposalKind.Audio =>
                [new AutomationPlanStep(
                    stepId,
                    AutomationPlanActionType.PlayAudio,
                    mediaReferenceId: request.SelectedMediaReferenceIds.Count > 0
                        ? request.SelectedMediaReferenceIds[0]
                        : null)],
            SmartActionProposalKind.Text =>
                [new AutomationPlanStep(
                    stepId,
                    AutomationPlanActionType.InsertText,
                    textValue: smartProposal.TextValue)],
            _ => [],
        };
    }

    private static List<AutomationMissingInformation> GetMissingInformation(
        SmartActionParseResult parseResult,
        AutomationIntentRequest request,
        IReadOnlyList<AutomationPlanStep> steps)
    {
        var missing = new List<AutomationMissingInformation>();
        if (steps.Count == 0)
        {
            missing.Add(AutomationMissingInformation.Action);
        }

        if (request.SelectedKey is null)
        {
            missing.Add(AutomationMissingInformation.Trigger);
            missing.Add(AutomationMissingInformation.Device);
            missing.Add(AutomationMissingInformation.Key);
        }

        if (parseResult.Proposal?.Kind == SmartActionProposalKind.Application)
        {
            missing.Add(AutomationMissingInformation.Application);
        }

        if (parseResult.Proposal?.Kind == SmartActionProposalKind.Audio &&
            request.SelectedMediaReferenceIds.Count == 0)
        {
            missing.Add(AutomationMissingInformation.Audio);
        }

        return missing;
    }

    private static AutomationIntentLanguage DetectLanguage(string text) =>
        text.Any(character => character is >= '\u0600' and <= '\u06FF')
            ? AutomationIntentLanguage.Persian
            : AutomationIntentLanguage.English;

    private static decimal GetConfidence(
        SmartActionParseResult parseResult,
        AutomationTriggerProposal? trigger,
        List<AutomationMissingInformation> missingInformation)
    {
        if (!parseResult.IsSuccess)
        {
            return 0;
        }

        var confidence = trigger is null ? 0.70m : 0.90m;
        return missingInformation.Count > 0 ? confidence - 0.15m : confidence;
    }

    private static string CreateSummary(
        SmartActionProposal? proposal,
        List<AutomationMissingInformation> missingInformation)
    {
        if (proposal is null)
        {
            return "More information is required before an action can be proposed.";
        }

        var action = proposal.Kind switch
        {
            SmartActionProposalKind.Notepad => "Open Notepad",
            SmartActionProposalKind.Application => "Open a reviewed application",
            SmartActionProposalKind.Audio => "Play a reviewed local audio asset",
            SmartActionProposalKind.Text => "Insert reviewed text",
            _ => "Unsupported action",
        };
        return missingInformation.Count == 0
            ? action
            : $"{action}. Additional information is required before saving.";
    }
}
