using System.Collections.ObjectModel;
using System.IO;
using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class AutomationComposerPreviewViewModel : ObservableObject, IDisposable
{
    private readonly IAutomationPlanProvider provider;
    private readonly Action<AutomationPlanProposal?> reviewedProposalChanged;
    private readonly AsyncRelayCommand generatePreviewCommand;
    private CancellationTokenSource? previewCancellation;
    private AutomationKeySelection? selectedKey;
    private string prompt = string.Empty;
    private string statusText = "Waiting for a request.";
    private string summaryText = string.Empty;
    private string confidenceText = string.Empty;
    private bool hasPreview;
    private bool isReadyToSave;
    private bool isBusy;
    private bool hasPublishedReviewedProposal;
    private int isDisposed;

    public AutomationComposerPreviewViewModel(
        IAutomationPlanProvider provider,
        Action<AutomationPlanProposal?>? reviewedProposalChanged = null)
    {
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        this.reviewedProposalChanged = reviewedProposalChanged ?? (_ => { });
        generatePreviewCommand = new AsyncRelayCommand(
            _ => GeneratePreviewAsync(),
            _ => !isBusy && !string.IsNullOrWhiteSpace(Prompt));
        GeneratePreviewCommand = generatePreviewCommand;
    }

    public string Prompt
    {
        get => prompt;
        set
        {
            if (SetProperty(ref prompt, value))
            {
                CancelPreview();
                ClearPreview("Request changed. Generate a new preview.");
                generatePreviewCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusText
    {
        get => statusText;
        private set => SetProperty(ref statusText, value);
    }

    public string SummaryText
    {
        get => summaryText;
        private set => SetProperty(ref summaryText, value);
    }

    public string ConfidenceText
    {
        get => confidenceText;
        private set => SetProperty(ref confidenceText, value);
    }

    public bool HasPreview
    {
        get => hasPreview;
        private set => SetProperty(ref hasPreview, value);
    }

    public bool IsReadyToSave
    {
        get => isReadyToSave;
        private set => SetProperty(ref isReadyToSave, value);
    }

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                generatePreviewCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public ObservableCollection<AutomationPlanStepPreviewViewModel> Steps { get; } = [];

    public ObservableCollection<string> RequiredPermissions { get; } = [];

    public ObservableCollection<string> MissingInformation { get; } = [];

    public ObservableCollection<string> Warnings { get; } = [];

    public System.Windows.Input.ICommand GeneratePreviewCommand { get; }

    public void SetSelectedKey(AutomationKeySelection? value)
    {
        if (selectedKey == value)
        {
            return;
        }

        selectedKey = value;
        CancelPreview();
        ClearPreview("Target changed. Generate a new preview.");
    }

    internal async Task GeneratePreviewAsync()
    {
        ObjectDisposedException.ThrowIf(isDisposed != 0, this);
        if (IsBusy || string.IsNullOrWhiteSpace(Prompt))
        {
            return;
        }

        CancelPreview();
        ClearPreview("Creating a safe preview...");
        var cancellation = new CancellationTokenSource();
        previewCancellation = cancellation;
        IsBusy = true;
        StatusText = "Creating a safe preview...";
        try
        {
            var request = new AutomationIntentRequest(Prompt, selectedKey);
            var proposal = await provider.CreateProposalAsync(request, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            var validation = AutomationPlanValidator.Validate(proposal);
            if (!validation.IsValid)
            {
                ClearPreview("Provider output failed validation.");
                return;
            }

            Replace(Steps, proposal.Steps.Select(step => new AutomationPlanStepPreviewViewModel(step)));
            Replace(RequiredPermissions, proposal.RequiredPermissions.Select(value => value.ToString()));
            Replace(MissingInformation, proposal.MissingInformation.Select(value => value.ToString()));
            Replace(Warnings, proposal.Warnings.Select(value => value.ToString()));
            SummaryText = proposal.HumanReadableSummary;
            ConfidenceText = proposal.Confidence.ToString("P0", System.Globalization.CultureInfo.InvariantCulture);
            HasPreview = true;
            IsReadyToSave = validation.IsReadyToSave;
            StatusText = validation.IsReadyToSave
                ? "Preview is complete. Saving is not enabled in this phase."
                : "Preview needs more information and cannot be saved.";
            PublishReviewedProposal(proposal);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Prompt or target changed; the replacement state is already visible.
        }
        catch (ArgumentException)
        {
            ClearPreview("The request is outside the safe preview boundary.");
        }
        catch (Exception exception) when (exception is
            InvalidOperationException or
            IOException or
            TimeoutException or
            System.Net.Http.HttpRequestException)
        {
            ClearPreview("The proposal provider is unavailable.");
        }
        finally
        {
            if (ReferenceEquals(previewCancellation, cancellation))
            {
                previewCancellation = null;
                IsBusy = false;
            }

            cancellation.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) == 0)
        {
            CancelPreview();
            ClearPublishedReviewedProposal();
        }
    }

    private void CancelPreview()
    {
        previewCancellation?.Cancel();
        previewCancellation = null;
        IsBusy = false;
    }

    private void ClearPreview(string status)
    {
        ClearPublishedReviewedProposal();
        Steps.Clear();
        RequiredPermissions.Clear();
        MissingInformation.Clear();
        Warnings.Clear();
        SummaryText = string.Empty;
        ConfidenceText = string.Empty;
        HasPreview = false;
        IsReadyToSave = false;
        StatusText = status;
    }

    private void PublishReviewedProposal(AutomationPlanProposal proposal)
    {
        reviewedProposalChanged(proposal);
        hasPublishedReviewedProposal = true;
    }

    private void ClearPublishedReviewedProposal()
    {
        if (!hasPublishedReviewedProposal)
        {
            return;
        }

        hasPublishedReviewedProposal = false;
        reviewedProposalChanged(null);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values)
    {
        target.Clear();
        foreach (var value in values)
        {
            target.Add(value);
        }
    }
}

internal sealed class AutomationPlanStepPreviewViewModel
{
    public AutomationPlanStepPreviewViewModel(AutomationPlanStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        Action = step.ActionType.ToString();
        RunMode = step.RunMode.ToString();
        Timeout = $"{step.TimeoutMilliseconds} ms";
        Detail = step.ActionType switch
        {
            AutomationPlanActionType.InsertText => step.TextValue ?? "Text required",
            AutomationPlanActionType.OpenApplication => step.ApplicationReferenceId is null
                ? "Application selection required"
                : "Reviewed application selected",
            AutomationPlanActionType.PlayAudio => step.MediaReferenceId is null
                ? "Audio selection required"
                : "Reviewed audio selected",
            _ => "Built-in allowlisted action",
        };
    }

    public string Action { get; }

    public string RunMode { get; }

    public string Timeout { get; }

    public string Detail { get; }
}
