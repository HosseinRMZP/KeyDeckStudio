using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class LocalAutomationWorkflowApprovalViewModel : ObservableObject, IDisposable
{
    private readonly LocalAutomationWorkflowSubmissionCoordinator coordinator;
    private readonly AsyncRelayCommand confirmAndSubmitCommand;
    private Guid? reviewedProposalId;
    private LocalAutomationApprovalState state;
    private bool isReady;
    private bool isBusy;
    private long generation;
    private int isDisposed;

    internal LocalAutomationWorkflowApprovalViewModel(
        LocalAutomationWorkflowSubmissionCoordinator coordinator)
    {
        this.coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        state = coordinator.IsEnabled
            ? LocalAutomationApprovalState.WaitingForReview
            : LocalAutomationApprovalState.Disabled;
        confirmAndSubmitCommand = new AsyncRelayCommand(
            _ => SubmitCurrentAsync(CancellationToken.None),
            _ => CanSubmit);
        ConfirmAndSubmitCommand = confirmAndSubmitCommand;
    }

    internal Guid? ReviewedProposalId
    {
        get => reviewedProposalId;
        private set => SetProperty(ref reviewedProposalId, value);
    }

    public LocalAutomationApprovalState State
    {
        get => state;
        private set
        {
            if (SetProperty(ref state, value))
            {
                OnPropertyChanged(nameof(StateCode));
            }
        }
    }

    public string StateCode => State.ToString();

    public bool HasReviewedProposal => ReviewedProposalId.HasValue;

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                confirmAndSubmitCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool CanSubmit =>
        coordinator.IsEnabled &&
        ReviewedProposalId.HasValue &&
        isReady &&
        !IsBusy &&
        !coordinator.IsSubmissionPending;

    public System.Windows.Input.ICommand ConfirmAndSubmitCommand { get; }

    internal void SetReviewedProposal(AutomationPlanProposal? proposal)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref isDisposed) != 0, this);
        var validation = proposal is null ? null : AutomationPlanValidator.Validate(proposal);
        coordinator.SetReviewedProposal(proposal);
        Interlocked.Increment(ref generation);
        ReviewedProposalId = proposal?.ProposalId;
        isReady = validation?.IsReadyToSave == true;
        IsBusy = false;
        State = !coordinator.IsEnabled
            ? LocalAutomationApprovalState.Disabled
            : proposal is null
                ? LocalAutomationApprovalState.WaitingForReview
                : isReady
                    ? LocalAutomationApprovalState.ReadyForApproval
                    : LocalAutomationApprovalState.ProposalNotReady;
        OnPropertyChanged(nameof(HasReviewedProposal));
        OnPropertyChanged(nameof(CanSubmit));
        confirmAndSubmitCommand.RaiseCanExecuteChanged();
    }

    internal async Task<LocalAutomationApprovalState> SubmitCurrentAsync(
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref isDisposed) != 0, this);
        var proposalId = ReviewedProposalId;
        if (!CanSubmit || !proposalId.HasValue)
        {
            return State;
        }

        var submissionGeneration = Volatile.Read(ref generation);
        IsBusy = true;
        State = LocalAutomationApprovalState.Submitting;
        try
        {
            var result = await coordinator.SubmitAsync(proposalId.Value, cancellationToken);
            if (Volatile.Read(ref generation) != submissionGeneration)
            {
                return State;
            }

            State = Map(result.Status);
            if (ReleasesReviewedProposal(result.Status))
            {
                ReviewedProposalId = null;
                isReady = false;
                OnPropertyChanged(nameof(HasReviewedProposal));
                OnPropertyChanged(nameof(CanSubmit));
            }

            return State;
        }
        finally
        {
            if (Volatile.Read(ref generation) == submissionGeneration)
            {
                IsBusy = false;
            }

            confirmAndSubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
        {
            return;
        }

        Interlocked.Increment(ref generation);
        if (ReviewedProposalId.HasValue)
        {
            coordinator.SetReviewedProposal(null);
        }

        ReviewedProposalId = null;
        isReady = false;
        IsBusy = false;
    }

    private static bool ReleasesReviewedProposal(LocalAutomationSubmissionStatus status) =>
        status is
            LocalAutomationSubmissionStatus.Submitted or
            LocalAutomationSubmissionStatus.SavedDraftRequiresRuntimeUpgrade or
            LocalAutomationSubmissionStatus.Canceled or
            LocalAutomationSubmissionStatus.AgentUnavailable or
            LocalAutomationSubmissionStatus.Rejected;

    private static LocalAutomationApprovalState Map(LocalAutomationSubmissionStatus status) =>
        status switch
        {
            LocalAutomationSubmissionStatus.Submitted => LocalAutomationApprovalState.Submitted,
            LocalAutomationSubmissionStatus.SavedDraftRequiresRuntimeUpgrade =>
                LocalAutomationApprovalState.SavedDraftRequiresRuntimeUpgrade,
            LocalAutomationSubmissionStatus.Disabled => LocalAutomationApprovalState.Disabled,
            LocalAutomationSubmissionStatus.NoReviewedProposal =>
                LocalAutomationApprovalState.WaitingForReview,
            LocalAutomationSubmissionStatus.ProposalChanged =>
                LocalAutomationApprovalState.ProposalChanged,
            LocalAutomationSubmissionStatus.ProposalNotReady =>
                LocalAutomationApprovalState.ProposalNotReady,
            LocalAutomationSubmissionStatus.Busy => LocalAutomationApprovalState.Submitting,
            LocalAutomationSubmissionStatus.Superseded =>
                LocalAutomationApprovalState.ProposalChanged,
            LocalAutomationSubmissionStatus.Canceled => LocalAutomationApprovalState.Canceled,
            LocalAutomationSubmissionStatus.AgentUnavailable =>
                LocalAutomationApprovalState.AgentUnavailable,
            LocalAutomationSubmissionStatus.Rejected => LocalAutomationApprovalState.Rejected,
            _ => LocalAutomationApprovalState.Rejected,
        };
}

internal enum LocalAutomationApprovalState
{
    Disabled = 0,
    WaitingForReview = 1,
    ReadyForApproval = 2,
    ProposalNotReady = 3,
    Submitting = 4,
    Submitted = 5,
    SavedDraftRequiresRuntimeUpgrade = 6,
    ProposalChanged = 7,
    Canceled = 8,
    AgentUnavailable = 9,
    Rejected = 10,
}
