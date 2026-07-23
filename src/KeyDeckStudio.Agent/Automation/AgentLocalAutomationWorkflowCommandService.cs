using System.IO;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Agent.Automation;

internal interface IAgentLocalAutomationWorkflowCommandService
{
    Task<LocalAutomationWorkflowResult> ExecuteAsync(
        LocalAutomationWorkflowCommandDto command,
        CancellationToken cancellationToken);
}

internal sealed class AgentLocalAutomationWorkflowCommandService(
    IDbContextFactory<KeyDeckDbContext> contextFactory) : IAgentLocalAutomationWorkflowCommandService
{
    public Task<LocalAutomationWorkflowResult> ExecuteAsync(
        LocalAutomationWorkflowCommandDto command,
        CancellationToken cancellationToken)
    {
        var request = LocalAutomationWorkflowContractMapper.Map(command);
        var plans = new AutomationPlanRepository(contextFactory);
        var drafts = new AutomationPlanBindingDraftWriter(contextFactory);
        var resolver = RejectingAutomationResourceResolver.Instance;
        var workflow = new LocalAutomationWorkflow(
            plans,
            new AutomationPlanAssignmentService(plans, resolver, drafts),
            new AutomationPlanBindingPromotionService(
                drafts,
                plans,
                resolver,
                new AutomationPlanLiveBindingWriter(contextFactory)));
        return workflow.SaveAndAssignAsync(request, cancellationToken);
    }

    private sealed class RejectingAutomationResourceResolver : IAutomationResourceResolver
    {
        internal static RejectingAutomationResourceResolver Instance { get; } = new();

        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new AutomationResourceResolution(
                AutomationResourceResolutionStatus.NotFound,
                expectedKind));
        }
    }
}

internal static class LocalAutomationWorkflowContractMapper
{
    private static readonly Guid ValidationRequestId =
        new("8f764ad8-c33d-4ab4-80c0-f0141439e3a5");

    internal static LocalAutomationWorkflowRequest Map(LocalAutomationWorkflowCommandDto command)
    {
        ArgumentNullException.ThrowIfNull(command);
        PipeContractValidator.ValidateRequest(new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            ValidationRequestId,
            AgentRequestKind.SubmitLocalAutomationWorkflow,
            LocalAutomationWorkflow: command));

        var source = command.Proposal ??
            throw new InvalidDataException("The local automation proposal is missing.");
        var proposal = new AutomationPlanProposal(
            source.ProposalId,
            source.OriginalUserText,
            Map(source.DetectedLanguage),
            source.DetectedTrigger is null ? null : Map(source.DetectedTrigger),
            source.Steps.Select(Map),
            Map(source.ExecutionPolicy),
            source.RequiredPermissions.Select(Map),
            source.MissingInformation.Select(Map),
            source.Warnings.Select(Map),
            source.Confidence,
            source.HumanReadableSummary);
        if (!AutomationPlanValidator.Validate(proposal).IsValid)
        {
            throw new InvalidDataException("The mapped local automation proposal is invalid.");
        }

        return new LocalAutomationWorkflowRequest(
            proposal,
            command.ConfirmedProposalId,
            command.PlanId,
            command.ExpectedPlanRevision,
            command.PlanOperationId,
            command.BindingId,
            command.ExpectedAssignmentRevision,
            command.AssignmentOperationId,
            command.PromotionOperationId,
            command.OccurredAtUtc);
    }

    private static AutomationTriggerProposal Map(AutomationTriggerProposalDto value) => new(
        Map(value.Kind),
        value.DeviceId,
        value.ScanCode,
        value.VirtualKey,
        value.IsExtended,
        value.ApplicationReferenceId);

    private static AutomationPlanStep Map(AutomationPlanStepDto value) => new(
        value.StepId,
        Map(value.ActionType),
        Map(value.RunMode),
        value.TimeoutMilliseconds,
        value.DependsOn,
        value.TextValue,
        value.ApplicationReferenceId,
        value.MediaReferenceId);

    private static AutomationIntentLanguage Map(AutomationIntentLanguageDto value) => value switch
    {
        AutomationIntentLanguageDto.Unknown => AutomationIntentLanguage.Unknown,
        AutomationIntentLanguageDto.Persian => AutomationIntentLanguage.Persian,
        AutomationIntentLanguageDto.English => AutomationIntentLanguage.English,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanTriggerKind Map(AutomationPlanTriggerKindDto value) => value switch
    {
        AutomationPlanTriggerKindDto.Press => AutomationPlanTriggerKind.Press,
        AutomationPlanTriggerKindDto.Hold => AutomationPlanTriggerKind.Hold,
        AutomationPlanTriggerKindDto.AppStarted => AutomationPlanTriggerKind.AppStarted,
        AutomationPlanTriggerKindDto.ManualButton => AutomationPlanTriggerKind.ManualButton,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanActionType Map(AutomationPlanActionTypeDto value) => value switch
    {
        AutomationPlanActionTypeDto.OpenNotepad => AutomationPlanActionType.OpenNotepad,
        AutomationPlanActionTypeDto.OpenApplication => AutomationPlanActionType.OpenApplication,
        AutomationPlanActionTypeDto.PlayAudio => AutomationPlanActionType.PlayAudio,
        AutomationPlanActionTypeDto.InsertText => AutomationPlanActionType.InsertText,
        AutomationPlanActionTypeDto.PlayVideo => AutomationPlanActionType.PlayVideo,
        AutomationPlanActionTypeDto.WaitForMediaCompletion => AutomationPlanActionType.WaitForMediaCompletion,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanRunMode Map(AutomationPlanRunModeDto value) => value switch
    {
        AutomationPlanRunModeDto.Sequential => AutomationPlanRunMode.Sequential,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationExecutionPolicy Map(AutomationExecutionPolicyDto value) => value switch
    {
        AutomationExecutionPolicyDto.IgnoreWhileRunningAndStopOnFailure =>
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPermissionRequirement Map(AutomationPermissionRequirementDto value) => value switch
    {
        AutomationPermissionRequirementDto.LaunchApplication => AutomationPermissionRequirement.LaunchApplication,
        AutomationPermissionRequirementDto.ReadLocalAudio => AutomationPermissionRequirement.ReadLocalAudio,
        AutomationPermissionRequirementDto.InsertForegroundText => AutomationPermissionRequirement.InsertForegroundText,
        AutomationPermissionRequirementDto.ReadLocalVideo => AutomationPermissionRequirement.ReadLocalVideo,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationMissingInformation Map(AutomationMissingInformationDto value) => value switch
    {
        AutomationMissingInformationDto.Action => AutomationMissingInformation.Action,
        AutomationMissingInformationDto.Trigger => AutomationMissingInformation.Trigger,
        AutomationMissingInformationDto.Device => AutomationMissingInformation.Device,
        AutomationMissingInformationDto.Key => AutomationMissingInformation.Key,
        AutomationMissingInformationDto.Application => AutomationMissingInformation.Application,
        AutomationMissingInformationDto.Audio => AutomationMissingInformation.Audio,
        AutomationMissingInformationDto.Video => AutomationMissingInformation.Video,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanWarning Map(AutomationPlanWarningDto value) => value switch
    {
        AutomationPlanWarningDto.ForegroundKeyNotSuppressed => AutomationPlanWarning.ForegroundKeyNotSuppressed,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static InvalidDataException InvalidEnum(string fieldName) =>
        new($"The local automation {fieldName} value is unsupported.");
}
