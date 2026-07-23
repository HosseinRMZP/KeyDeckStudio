using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationComposerPreviewViewModelTests
{
    private static readonly AutomationKeySelection SelectedKey = new(
        "kbd_test",
        ScanCode: 0x4F,
        VirtualKey: 0x61,
        IsExtended: false);

    [Fact]
    public void ProductionMainViewModelKeepsPreviewFeatureDisabled()
    {
        using var agentClient = new AgentClient();
        using var viewModel = new MainViewModel(
            agentClient,
            new AgentProcessLauncher(),
            new JsonKeyboardLayoutRepository());

        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.AutomationComposerPreview]);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.LocalAutomationWorkflow]);
        Assert.False(viewModel.IsAutomationComposerPreviewEnabled);
        Assert.False(viewModel.IsLocalAutomationWorkflowEnabled);
        Assert.False(viewModel.LocalAutomationWorkflowSubmission.IsEnabled);
    }

    [Fact]
    public async Task MainViewModelPublishesValidatedPreviewAndClearsItWhenInputsChange()
    {
        using var agentClient = new AgentClient();
        using var viewModel = new MainViewModel(
            agentClient,
            new AgentProcessLauncher(),
            new JsonKeyboardLayoutRepository(),
            automationComposerPreviewEnabled: true,
            automationPlanProvider: new DeterministicAutomationPlanProvider(),
            localAutomationWorkflowEnabled: true);
        viewModel.AutomationComposerPreview.SetSelectedKey(SelectedKey);
        viewModel.AutomationComposerPreview.Prompt = "Open Notepad";

        await viewModel.AutomationComposerPreview.GeneratePreviewAsync();

        Assert.True(viewModel.IsLocalAutomationWorkflowEnabled);
        Assert.True(viewModel.LocalAutomationWorkflowSubmission.HasReviewedProposal);

        viewModel.AutomationComposerPreview.Prompt = "Play audio";

        Assert.False(viewModel.LocalAutomationWorkflowSubmission.HasReviewedProposal);

        viewModel.AutomationComposerPreview.Prompt = "Open Notepad";
        await viewModel.AutomationComposerPreview.GeneratePreviewAsync();
        Assert.True(viewModel.LocalAutomationWorkflowSubmission.HasReviewedProposal);

        viewModel.AutomationComposerPreview.SetSelectedKey(null);

        Assert.False(viewModel.LocalAutomationWorkflowSubmission.HasReviewedProposal);
    }

    [Fact]
    public async Task DeterministicPreviewShowsTypedPlanWithoutSaveOrExecution()
    {
        using var viewModel = new AutomationComposerPreviewViewModel(
            new DeterministicAutomationPlanProvider());
        viewModel.SetSelectedKey(SelectedKey);
        viewModel.Prompt = "Open Notepad";

        await viewModel.GeneratePreviewAsync();

        var step = Assert.Single(viewModel.Steps);
        Assert.Equal("OpenNotepad", step.Action);
        Assert.Equal("Built-in allowlisted action", step.Detail);
        Assert.Equal("LaunchApplication", Assert.Single(viewModel.RequiredPermissions));
        Assert.Equal("ForegroundKeyNotSuppressed", Assert.Single(viewModel.Warnings));
        Assert.Empty(viewModel.MissingInformation);
        Assert.True(viewModel.HasPreview);
        Assert.True(viewModel.IsReadyToSave);
        Assert.Contains("Saving is not enabled", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingTriggerRemainsPreviewableButNotReady()
    {
        using var viewModel = new AutomationComposerPreviewViewModel(
            new DeterministicAutomationPlanProvider())
        {
            Prompt = "Open Notepad",
        };

        await viewModel.GeneratePreviewAsync();

        Assert.True(viewModel.HasPreview);
        Assert.False(viewModel.IsReadyToSave);
        Assert.Contains("Trigger", viewModel.MissingInformation);
        Assert.Contains("Device", viewModel.MissingInformation);
        Assert.Contains("Key", viewModel.MissingInformation);
    }

    [Fact]
    public async Task InvalidProviderOutputFailsClosed()
    {
        var invalidProposal = new AutomationPlanProposal(
            Guid.NewGuid(),
            "Open Notepad",
            AutomationIntentLanguage.English,
            new AutomationTriggerProposal(AutomationPlanTriggerKind.ManualButton),
            [new AutomationPlanStep(Guid.NewGuid(), AutomationPlanActionType.OpenNotepad)],
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            [],
            [],
            [],
            1,
            "Open Notepad");
        AutomationPlanProposal? reviewedProposal = null;
        using var viewModel = new AutomationComposerPreviewViewModel(
            new StubPlanProvider((_, _) => Task.FromResult(invalidProposal)),
            proposal => reviewedProposal = proposal)
        {
            Prompt = "Open Notepad",
        };

        await viewModel.GeneratePreviewAsync();

        Assert.False(viewModel.HasPreview);
        Assert.False(viewModel.IsReadyToSave);
        Assert.Empty(viewModel.Steps);
        Assert.Null(reviewedProposal);
        Assert.Equal("Provider output failed validation.", viewModel.StatusText);
    }

    [Fact]
    public async Task DisposingPreviewClearsPublishedProposal()
    {
        AutomationPlanProposal? reviewedProposal = null;
        var viewModel = new AutomationComposerPreviewViewModel(
            new DeterministicAutomationPlanProvider(),
            proposal => reviewedProposal = proposal);
        viewModel.SetSelectedKey(SelectedKey);
        viewModel.Prompt = "Open Notepad";
        await viewModel.GeneratePreviewAsync();
        Assert.NotNull(reviewedProposal);

        viewModel.Dispose();

        Assert.Null(reviewedProposal);
    }

    [Fact]
    public async Task ProviderFailureDoesNotEscapeIntoTheUiThread()
    {
        using var viewModel = new AutomationComposerPreviewViewModel(
            new StubPlanProvider((_, _) => throw new TimeoutException()))
        {
            Prompt = "Open Notepad",
        };

        await viewModel.GeneratePreviewAsync();

        Assert.False(viewModel.HasPreview);
        Assert.False(viewModel.IsReadyToSave);
        Assert.Equal("The proposal provider is unavailable.", viewModel.StatusText);
    }

    [Fact]
    public async Task ChangingPromptCancelsAndDiscardsInflightPreview()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var viewModel = new AutomationComposerPreviewViewModel(
            new StubPlanProvider(async (_, cancellationToken) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new InvalidOperationException("Unreachable after cancellation.");
            }))
        {
            Prompt = "Open Notepad",
        };

        var generation = viewModel.GeneratePreviewAsync();
        await started.Task;
        viewModel.Prompt = "Play audio";
        await generation;

        Assert.False(viewModel.HasPreview);
        Assert.False(viewModel.IsBusy);
        Assert.Equal("Request changed. Generate a new preview.", viewModel.StatusText);
    }

    private sealed class StubPlanProvider(
        Func<AutomationIntentRequest, CancellationToken, Task<AutomationPlanProposal>> handler)
        : IAutomationPlanProvider
    {
        public Task<AutomationPlanProposal> CreateProposalAsync(
            AutomationIntentRequest request,
            CancellationToken cancellationToken) => handler(request, cancellationToken);
    }
}
