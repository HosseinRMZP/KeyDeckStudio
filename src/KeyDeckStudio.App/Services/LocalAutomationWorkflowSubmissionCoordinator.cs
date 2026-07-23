using System.IO;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.App.Services;

internal sealed class LocalAutomationWorkflowSubmissionCoordinator : IDisposable
{
    private readonly IAgentClient agentClient;
    private readonly bool isEnabled;
    private readonly TimeProvider timeProvider;
    private readonly object sync = new();
    private AutomationPlanProposal? reviewedProposal;
    private CancellationTokenSource? activeCancellation;
    private long generation;
    private bool isSubmissionPending;
    private int isDisposed;

    internal LocalAutomationWorkflowSubmissionCoordinator(IAgentClient agentClient)
        : this(
            agentClient,
            FutureFeatureDefaults.Values[FutureProductFeature.AutomationComposerPreview],
            FutureFeatureDefaults.Values[FutureProductFeature.LocalAutomationWorkflow],
            TimeProvider.System)
    {
    }

    internal LocalAutomationWorkflowSubmissionCoordinator(
        IAgentClient agentClient,
        bool previewEnabled,
        bool workflowEnabled,
        TimeProvider timeProvider)
    {
        this.agentClient = agentClient ?? throw new ArgumentNullException(nameof(agentClient));
        this.timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        isEnabled = previewEnabled && workflowEnabled;
    }

    internal bool IsEnabled => isEnabled;

    internal bool HasReviewedProposal
    {
        get
        {
            lock (sync)
            {
                return reviewedProposal is not null;
            }
        }
    }

    internal bool IsSubmissionPending
    {
        get
        {
            lock (sync)
            {
                return isSubmissionPending;
            }
        }
    }

    internal void SetReviewedProposal(AutomationPlanProposal? proposal)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref isDisposed) != 0, this);
        if (proposal is not null && !AutomationPlanValidator.Validate(proposal).IsValid)
        {
            throw new ArgumentException("The reviewed automation proposal is invalid.", nameof(proposal));
        }

        CancellationTokenSource? cancellation;
        lock (sync)
        {
            reviewedProposal = proposal;
            generation++;
            cancellation = activeCancellation;
        }

        cancellation?.Cancel();
    }

    internal async Task<LocalAutomationSubmissionResult> SubmitAsync(
        Guid confirmedProposalId,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref isDisposed) != 0, this);

        AutomationPlanProposal proposal;
        CancellationTokenSource submissionCancellation;
        long submissionGeneration;
        lock (sync)
        {
            if (!isEnabled)
            {
                return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.Disabled);
            }

            if (isSubmissionPending)
            {
                return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.Busy);
            }

            if (reviewedProposal is null)
            {
                return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.NoReviewedProposal);
            }

            if (confirmedProposalId == Guid.Empty || reviewedProposal.ProposalId != confirmedProposalId)
            {
                return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.ProposalChanged);
            }

            if (!AutomationPlanValidator.Validate(reviewedProposal).IsReadyToSave)
            {
                return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.ProposalNotReady);
            }

            proposal = reviewedProposal;
            submissionGeneration = generation;
            submissionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            activeCancellation = submissionCancellation;
            isSubmissionPending = true;
        }

        try
        {
            var request = CreateRequest(proposal, confirmedProposalId);
            var response = await agentClient.SendAsync(request, submissionCancellation.Token)
                .ConfigureAwait(false);
            if (IsSuperseded(submissionGeneration))
            {
                return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.Superseded);
            }

            return MapResponse(response);
        }
        catch (OperationCanceledException)
        {
            return new LocalAutomationSubmissionResult(
                IsSuperseded(submissionGeneration)
                    ? LocalAutomationSubmissionStatus.Superseded
                    : LocalAutomationSubmissionStatus.Canceled);
        }
        catch (Exception exception) when (exception is
            IOException or
            TimeoutException or
            InvalidDataException)
        {
            return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.AgentUnavailable);
        }
        finally
        {
            lock (sync)
            {
                if (ReferenceEquals(activeCancellation, submissionCancellation))
                {
                    activeCancellation = null;
                    isSubmissionPending = false;
                }

                if (generation == submissionGeneration)
                {
                    reviewedProposal = null;
                    generation++;
                }
            }

            submissionCancellation.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
        {
            return;
        }

        CancellationTokenSource? cancellation;
        lock (sync)
        {
            reviewedProposal = null;
            generation++;
            cancellation = activeCancellation;
        }

        cancellation?.Cancel();
    }

    private AgentRequest CreateRequest(
        AutomationPlanProposal proposal,
        Guid confirmedProposalId) => new(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SubmitLocalAutomationWorkflow,
            LocalAutomationWorkflow: new LocalAutomationWorkflowCommandDto(
                PipeProtocolConstants.LocalAutomationWorkflowSchemaVersion,
                AutomationPlanProposalContractMapper.Map(proposal),
                confirmedProposalId,
                Guid.NewGuid(),
                0,
                Guid.NewGuid(),
                Guid.NewGuid(),
                0,
                Guid.NewGuid(),
                Guid.NewGuid(),
                timeProvider.GetUtcNow()));

    private bool IsSuperseded(long submissionGeneration)
    {
        lock (sync)
        {
            return generation != submissionGeneration;
        }
    }

    private static LocalAutomationSubmissionResult MapResponse(AgentResponse response)
    {
        if (response.IsSuccess)
        {
            return new LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus.Submitted);
        }

        return new LocalAutomationSubmissionResult(response.ErrorCode switch
        {
            "FEATURE_DISABLED" => LocalAutomationSubmissionStatus.Disabled,
            "AUTOMATION_RUNTIME_UPGRADE_REQUIRED" =>
                LocalAutomationSubmissionStatus.SavedDraftRequiresRuntimeUpgrade,
            "AUTOMATION_PROPOSAL_CHANGED" => LocalAutomationSubmissionStatus.ProposalChanged,
            "AUTOMATION_PROPOSAL_INVALID" => LocalAutomationSubmissionStatus.ProposalNotReady,
            "AUTOMATION_INFORMATION_MISSING" => LocalAutomationSubmissionStatus.ProposalNotReady,
            "REQUEST_TIMEOUT" => LocalAutomationSubmissionStatus.AgentUnavailable,
            _ => LocalAutomationSubmissionStatus.Rejected,
        });
    }
}

internal static class AutomationPlanProposalContractMapper
{
    internal static AutomationPlanProposalDto Map(AutomationPlanProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        if (!AutomationPlanValidator.Validate(proposal).IsReadyToSave)
        {
            throw new InvalidDataException("Only a ready reviewed proposal can be submitted.");
        }

        return new AutomationPlanProposalDto(
            proposal.ProposalId,
            proposal.OriginalUserText,
            Map(proposal.DetectedLanguage),
            proposal.DetectedTrigger is null ? null : Map(proposal.DetectedTrigger),
            proposal.Steps.Select(Map).ToArray(),
            Map(proposal.ExecutionPolicy),
            proposal.RequiredPermissions.Select(Map).ToArray(),
            proposal.MissingInformation.Select(Map).ToArray(),
            proposal.Warnings.Select(Map).ToArray(),
            proposal.Confidence,
            proposal.HumanReadableSummary);
    }

    private static AutomationTriggerProposalDto Map(AutomationTriggerProposal value) => new(
        Map(value.Kind),
        value.DeviceId,
        value.ScanCode,
        value.VirtualKey,
        value.IsExtended,
        value.ApplicationReferenceId);

    private static AutomationPlanStepDto Map(AutomationPlanStep value) => new(
        value.StepId,
        Map(value.ActionType),
        Map(value.RunMode),
        value.TimeoutMilliseconds,
        value.DependsOn.ToArray(),
        value.TextValue,
        value.ApplicationReferenceId,
        value.MediaReferenceId);

    private static AutomationIntentLanguageDto Map(AutomationIntentLanguage value) => value switch
    {
        AutomationIntentLanguage.Unknown => AutomationIntentLanguageDto.Unknown,
        AutomationIntentLanguage.Persian => AutomationIntentLanguageDto.Persian,
        AutomationIntentLanguage.English => AutomationIntentLanguageDto.English,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanTriggerKindDto Map(AutomationPlanTriggerKind value) => value switch
    {
        AutomationPlanTriggerKind.Press => AutomationPlanTriggerKindDto.Press,
        AutomationPlanTriggerKind.Hold => AutomationPlanTriggerKindDto.Hold,
        AutomationPlanTriggerKind.AppStarted => AutomationPlanTriggerKindDto.AppStarted,
        AutomationPlanTriggerKind.ManualButton => AutomationPlanTriggerKindDto.ManualButton,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanActionTypeDto Map(AutomationPlanActionType value) => value switch
    {
        AutomationPlanActionType.OpenNotepad => AutomationPlanActionTypeDto.OpenNotepad,
        AutomationPlanActionType.OpenApplication => AutomationPlanActionTypeDto.OpenApplication,
        AutomationPlanActionType.PlayAudio => AutomationPlanActionTypeDto.PlayAudio,
        AutomationPlanActionType.InsertText => AutomationPlanActionTypeDto.InsertText,
        AutomationPlanActionType.PlayVideo => AutomationPlanActionTypeDto.PlayVideo,
        AutomationPlanActionType.WaitForMediaCompletion => AutomationPlanActionTypeDto.WaitForMediaCompletion,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanRunModeDto Map(AutomationPlanRunMode value) => value switch
    {
        AutomationPlanRunMode.Sequential => AutomationPlanRunModeDto.Sequential,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationExecutionPolicyDto Map(AutomationExecutionPolicy value) => value switch
    {
        AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure =>
            AutomationExecutionPolicyDto.IgnoreWhileRunningAndStopOnFailure,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPermissionRequirementDto Map(AutomationPermissionRequirement value) => value switch
    {
        AutomationPermissionRequirement.LaunchApplication =>
            AutomationPermissionRequirementDto.LaunchApplication,
        AutomationPermissionRequirement.ReadLocalAudio =>
            AutomationPermissionRequirementDto.ReadLocalAudio,
        AutomationPermissionRequirement.InsertForegroundText =>
            AutomationPermissionRequirementDto.InsertForegroundText,
        AutomationPermissionRequirement.ReadLocalVideo =>
            AutomationPermissionRequirementDto.ReadLocalVideo,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationMissingInformationDto Map(AutomationMissingInformation value) => value switch
    {
        AutomationMissingInformation.Action => AutomationMissingInformationDto.Action,
        AutomationMissingInformation.Trigger => AutomationMissingInformationDto.Trigger,
        AutomationMissingInformation.Device => AutomationMissingInformationDto.Device,
        AutomationMissingInformation.Key => AutomationMissingInformationDto.Key,
        AutomationMissingInformation.Application => AutomationMissingInformationDto.Application,
        AutomationMissingInformation.Audio => AutomationMissingInformationDto.Audio,
        AutomationMissingInformation.Video => AutomationMissingInformationDto.Video,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static AutomationPlanWarningDto Map(AutomationPlanWarning value) => value switch
    {
        AutomationPlanWarning.ForegroundKeyNotSuppressed =>
            AutomationPlanWarningDto.ForegroundKeyNotSuppressed,
        _ => throw InvalidEnum(nameof(value)),
    };

    private static InvalidDataException InvalidEnum(string fieldName) =>
        new($"The reviewed automation {fieldName} value is unsupported.");
}

internal enum LocalAutomationSubmissionStatus
{
    Submitted = 0,
    SavedDraftRequiresRuntimeUpgrade = 1,
    Disabled = 2,
    NoReviewedProposal = 3,
    ProposalChanged = 4,
    ProposalNotReady = 5,
    Busy = 6,
    Superseded = 7,
    Canceled = 8,
    AgentUnavailable = 9,
    Rejected = 10,
}

internal sealed record LocalAutomationSubmissionResult(LocalAutomationSubmissionStatus Status);
