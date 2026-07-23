using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;

namespace KeyDeckStudio.IntegrationTests;

public sealed class LocalAutomationWorkflowApprovalViewModelTests
{
    private static readonly AutomationKeySelection SelectedKey = new(
        "kbd_approval",
        ScanCode: 0x4F,
        VirtualKey: 0x61,
        IsExtended: false);

    [Fact]
    public async Task EnabledPreviewBecomesExactReadyApprovalAndSubmitsOnce()
    {
        AgentRequest? observed = null;
        var client = new RecordingAgentClient((request, _) =>
        {
            observed = request;
            return Task.FromResult(AgentResponse.CreateSuccess(request.RequestId));
        });
        using var viewModel = CreateMainViewModel(client);
        await GenerateReadyPreviewAsync(viewModel);
        var proposalId = Assert.IsType<Guid>(
            viewModel.LocalAutomationWorkflowApproval.ReviewedProposalId);

        var result = await viewModel.LocalAutomationWorkflowApproval.SubmitCurrentAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalAutomationApprovalState.Submitted, result);
        Assert.Equal(1, client.RequestCount);
        Assert.Equal(
            proposalId,
            Assert.IsType<LocalAutomationWorkflowCommandDto>(
                observed?.LocalAutomationWorkflow).ConfirmedProposalId);
        Assert.False(viewModel.LocalAutomationWorkflowApproval.HasReviewedProposal);
        Assert.False(viewModel.LocalAutomationWorkflowApproval.CanSubmit);
    }

    [Fact]
    public async Task DuplicateApprovalWhileSubmittingDoesNotSendAgain()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<AgentResponse>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new RecordingAgentClient((request, _) =>
        {
            started.SetResult();
            return release.Task;
        });
        using var viewModel = CreateMainViewModel(client);
        await GenerateReadyPreviewAsync(viewModel);

        var first = viewModel.LocalAutomationWorkflowApproval.SubmitCurrentAsync(
            CancellationToken.None);
        await started.Task;
        var duplicate = await viewModel.LocalAutomationWorkflowApproval.SubmitCurrentAsync(
            CancellationToken.None);
        release.SetResult(AgentResponse.CreateSuccess(Guid.NewGuid()));
        var completed = await first;

        Assert.Equal(LocalAutomationApprovalState.Submitting, duplicate);
        Assert.Equal(LocalAutomationApprovalState.Submitted, completed);
        Assert.Equal(1, client.RequestCount);
    }

    [Fact]
    public async Task PromptChangeClearsApprovalAndSupersedesInflightResult()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new RecordingAgentClient(async (_, cancellationToken) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Unreachable after cancellation.");
        });
        using var viewModel = CreateMainViewModel(client);
        await GenerateReadyPreviewAsync(viewModel);

        var submission = viewModel.LocalAutomationWorkflowApproval.SubmitCurrentAsync(
            CancellationToken.None);
        await started.Task;
        viewModel.AutomationComposerPreview.Prompt = "Play audio";
        var result = await submission;

        Assert.Equal(LocalAutomationApprovalState.WaitingForReview, result);
        Assert.Equal(
            LocalAutomationApprovalState.WaitingForReview,
            viewModel.LocalAutomationWorkflowApproval.State);
        Assert.False(viewModel.LocalAutomationWorkflowApproval.HasReviewedProposal);
        Assert.False(viewModel.LocalAutomationWorkflowApproval.CanSubmit);
        Assert.Equal(1, client.RequestCount);
    }

    [Fact]
    public async Task ProductionGatesKeepApprovalDisabledAndSendNothing()
    {
        var client = new RecordingAgentClient((request, _) =>
            Task.FromResult(AgentResponse.CreateSuccess(request.RequestId)));
        using var viewModel = new MainViewModel(
            client,
            new AgentProcessLauncher(),
            new JsonKeyboardLayoutRepository(),
            automationComposerPreviewEnabled: false,
            automationPlanProvider: new DeterministicAutomationPlanProvider(),
            localAutomationWorkflowEnabled: false);
        viewModel.AutomationComposerPreview.SetSelectedKey(SelectedKey);
        viewModel.AutomationComposerPreview.Prompt = "Open Notepad";
        await viewModel.AutomationComposerPreview.GeneratePreviewAsync();

        var result = await viewModel.LocalAutomationWorkflowApproval.SubmitCurrentAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalAutomationApprovalState.Disabled, result);
        Assert.False(viewModel.LocalAutomationWorkflowApproval.CanSubmit);
        Assert.False(
            viewModel.LocalAutomationWorkflowApproval.ConfirmAndSubmitCommand.CanExecute(null));
        Assert.Equal(0, client.RequestCount);
    }

    private static MainViewModel CreateMainViewModel(IAgentClient client) => new(
        client,
        new AgentProcessLauncher(),
        new JsonKeyboardLayoutRepository(),
        automationComposerPreviewEnabled: true,
        automationPlanProvider: new DeterministicAutomationPlanProvider(),
        localAutomationWorkflowEnabled: true);

    private static async Task GenerateReadyPreviewAsync(MainViewModel viewModel)
    {
        viewModel.AutomationComposerPreview.SetSelectedKey(SelectedKey);
        viewModel.AutomationComposerPreview.Prompt = "Open Notepad";
        await viewModel.AutomationComposerPreview.GeneratePreviewAsync();
        Assert.Equal(
            LocalAutomationApprovalState.ReadyForApproval,
            viewModel.LocalAutomationWorkflowApproval.State);
        Assert.True(viewModel.LocalAutomationWorkflowApproval.CanSubmit);
    }

    private sealed class RecordingAgentClient(
        Func<AgentRequest, CancellationToken, Task<AgentResponse>> handler) : IAgentClient
    {
        private int requestCount;

        internal int RequestCount => Volatile.Read(ref requestCount);

        public Task<AgentResponse> SendAsync(
            AgentRequest request,
            CancellationToken cancellationToken,
            TimeSpan? timeoutOverride = null)
        {
            Interlocked.Increment(ref requestCount);
            return handler(request, cancellationToken);
        }
    }
}
