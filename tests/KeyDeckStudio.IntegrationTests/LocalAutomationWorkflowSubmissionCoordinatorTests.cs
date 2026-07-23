using KeyDeckStudio.App.Services;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.IntegrationTests;

public sealed class LocalAutomationWorkflowSubmissionCoordinatorTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 7, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ProductionDefaultsRejectWithoutCallingAgent()
    {
        var client = new RecordingAgentClient((request, _) =>
            Task.FromResult(AgentResponse.CreateSuccess(request.RequestId)));
        using var coordinator = new LocalAutomationWorkflowSubmissionCoordinator(client);
        var proposal = CreateProposal();
        coordinator.SetReviewedProposal(proposal);

        var result = await coordinator.SubmitAsync(
            proposal.ProposalId,
            TestContext.Current.CancellationToken);

        Assert.False(coordinator.IsEnabled);
        Assert.Equal(LocalAutomationSubmissionStatus.Disabled, result.Status);
        Assert.Equal(0, client.RequestCount);
    }

    [Fact]
    public async Task EnabledSubmissionBuildsBoundedCommandAndReleasesTransientProposal()
    {
        AgentRequest? observed = null;
        var client = new RecordingAgentClient((request, _) =>
        {
            observed = request;
            return Task.FromResult(AgentResponse.CreateSuccess(request.RequestId));
        });
        using var coordinator = Enabled(client);
        var proposal = CreateProposal();
        coordinator.SetReviewedProposal(proposal);

        var result = await coordinator.SubmitAsync(
            proposal.ProposalId,
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalAutomationSubmissionStatus.Submitted, result.Status);
        Assert.False(coordinator.HasReviewedProposal);
        Assert.False(coordinator.IsSubmissionPending);
        Assert.NotNull(observed);
        Assert.Equal(AgentRequestKind.SubmitLocalAutomationWorkflow, observed.Kind);
        var command = Assert.IsType<LocalAutomationWorkflowCommandDto>(observed.LocalAutomationWorkflow);
        Assert.Equal(proposal.ProposalId, command.ConfirmedProposalId);
        Assert.Equal(proposal.OriginalUserText, command.Proposal.OriginalUserText);
        Assert.NotEqual(Guid.Empty, command.PlanId);
        Assert.NotEqual(Guid.Empty, command.BindingId);
        Assert.NotEqual(Guid.Empty, command.PlanOperationId);
        Assert.NotEqual(Guid.Empty, command.AssignmentOperationId);
        Assert.NotEqual(Guid.Empty, command.PromotionOperationId);
        Assert.Equal(0, command.ExpectedPlanRevision);
        Assert.Equal(0, command.ExpectedAssignmentRevision);
        Assert.Equal(OccurredAt, command.OccurredAtUtc);
        _ = PipeJsonProtocol.SerializeRequest(observed);
    }

    [Fact]
    public async Task ReplacingReviewedProposalCancelsAndSupersedesInflightSubmission()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new RecordingAgentClient(async (_, cancellationToken) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Unreachable after cancellation.");
        });
        using var coordinator = Enabled(client);
        var first = CreateProposal();
        var replacement = CreateProposal();
        coordinator.SetReviewedProposal(first);

        var submission = coordinator.SubmitAsync(first.ProposalId, CancellationToken.None);
        await started.Task;
        coordinator.SetReviewedProposal(replacement);
        var result = await submission;

        Assert.Equal(LocalAutomationSubmissionStatus.Superseded, result.Status);
        Assert.True(coordinator.HasReviewedProposal);
        Assert.False(coordinator.IsSubmissionPending);
        Assert.Equal(1, client.RequestCount);
    }

    [Fact]
    public async Task ConcurrentDoubleSubmitSendsOnlyOneRequest()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<AgentResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new RecordingAgentClient((request, _) =>
        {
            started.SetResult();
            return release.Task;
        });
        using var coordinator = Enabled(client);
        var proposal = CreateProposal();
        coordinator.SetReviewedProposal(proposal);

        var first = coordinator.SubmitAsync(proposal.ProposalId, CancellationToken.None);
        await started.Task;
        var duplicate = await coordinator.SubmitAsync(proposal.ProposalId, CancellationToken.None);
        release.SetResult(AgentResponse.CreateSuccess(Guid.Empty));
        var completed = await first;

        Assert.Equal(LocalAutomationSubmissionStatus.Busy, duplicate.Status);
        Assert.Equal(LocalAutomationSubmissionStatus.Submitted, completed.Status);
        Assert.Equal(1, client.RequestCount);
    }

    [Theory]
    [InlineData("FEATURE_DISABLED", (int)LocalAutomationSubmissionStatus.Disabled)]
    [InlineData("AUTOMATION_RUNTIME_UPGRADE_REQUIRED", (int)LocalAutomationSubmissionStatus.SavedDraftRequiresRuntimeUpgrade)]
    [InlineData("AUTOMATION_PROPOSAL_CHANGED", (int)LocalAutomationSubmissionStatus.ProposalChanged)]
    [InlineData("AUTOMATION_INFORMATION_MISSING", (int)LocalAutomationSubmissionStatus.ProposalNotReady)]
    [InlineData("AUTOMATION_PLAN_CONFLICT", (int)LocalAutomationSubmissionStatus.Rejected)]
    [InlineData("REQUEST_TIMEOUT", (int)LocalAutomationSubmissionStatus.AgentUnavailable)]
    public async Task AgentFailuresMapToClosedSafeStatus(
        string errorCode,
        int expected)
    {
        var client = new RecordingAgentClient((request, _) => Task.FromResult(
            AgentResponse.CreateFailure(request.RequestId, errorCode, "Untrusted detail.")));
        using var coordinator = Enabled(client);
        var proposal = CreateProposal();
        coordinator.SetReviewedProposal(proposal);

        var result = await coordinator.SubmitAsync(
            proposal.ProposalId,
            TestContext.Current.CancellationToken);

        Assert.Equal((LocalAutomationSubmissionStatus)expected, result.Status);
        Assert.False(coordinator.HasReviewedProposal);
    }

    [Fact]
    public async Task StaleConfirmationAndMissingProposalNeverReachAgent()
    {
        var client = new RecordingAgentClient((request, _) =>
            Task.FromResult(AgentResponse.CreateSuccess(request.RequestId)));
        using var coordinator = Enabled(client);

        var missing = await coordinator.SubmitAsync(
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        var proposal = CreateProposal();
        coordinator.SetReviewedProposal(proposal);
        var stale = await coordinator.SubmitAsync(
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        var incomplete = CreateProposal(ready: false);
        coordinator.SetReviewedProposal(incomplete);
        var notReady = await coordinator.SubmitAsync(
            incomplete.ProposalId,
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalAutomationSubmissionStatus.NoReviewedProposal, missing.Status);
        Assert.Equal(LocalAutomationSubmissionStatus.ProposalChanged, stale.Status);
        Assert.Equal(LocalAutomationSubmissionStatus.ProposalNotReady, notReady.Status);
        Assert.Equal(0, client.RequestCount);
    }

    [Fact]
    public async Task AgentTransportFailureMapsWithoutExposingExceptionDetail()
    {
        var client = new RecordingAgentClient((_, _) =>
            throw new IOException("Sensitive transport detail."));
        using var coordinator = Enabled(client);
        var proposal = CreateProposal();
        coordinator.SetReviewedProposal(proposal);

        var result = await coordinator.SubmitAsync(
            proposal.ProposalId,
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalAutomationSubmissionStatus.AgentUnavailable, result.Status);
        Assert.False(coordinator.HasReviewedProposal);
    }

    private static LocalAutomationWorkflowSubmissionCoordinator Enabled(IAgentClient client) =>
        new(client, previewEnabled: true, workflowEnabled: true, new FixedTimeProvider(OccurredAt));

    private static AutomationPlanProposal CreateProposal(bool ready = true) => new(
        Guid.NewGuid(),
        "Open Notepad",
        AutomationIntentLanguage.English,
        ready
            ? new AutomationTriggerProposal(
                AutomationPlanTriggerKind.Press,
                "kbd_submission",
                0x4f,
                0x61,
                false)
            : null,
        [new AutomationPlanStep(Guid.NewGuid(), AutomationPlanActionType.OpenNotepad)],
        AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
        [AutomationPermissionRequirement.LaunchApplication],
        ready
            ? []
            :
            [
                AutomationMissingInformation.Trigger,
                AutomationMissingInformation.Device,
                AutomationMissingInformation.Key,
            ],
        [AutomationPlanWarning.ForegroundKeyNotSuppressed],
        1m,
        "Open Notepad.");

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

    private sealed class FixedTimeProvider(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
