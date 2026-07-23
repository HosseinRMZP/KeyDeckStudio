using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.Tests;

public sealed class ApprovedAutomationPlanTests
{
    private static readonly DateTimeOffset ApprovedAt =
        new(2026, 7, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReadyProposalCreatesApprovedSnapshotWithoutRawPromptProperty()
    {
        var proposal = await CreateReadyProposalAsync();
        var planId = Guid.NewGuid();

        var result = AutomationPlanApprovalService.Approve(
            proposal,
            proposal.ProposalId,
            planId,
            ApprovedAt);

        Assert.True(result.IsApproved);
        Assert.Equal(planId, result.Plan!.PlanId);
        Assert.Equal(proposal.ProposalId, result.Plan.SourceProposalId);
        Assert.Equal(ApprovedAt, result.Plan.ApprovedAtUtc);
        Assert.Equal(AutomationPlanActionType.OpenNotepad, Assert.Single(result.Plan.Steps).ActionType);
        Assert.Equal(
            AutomationPermissionRequirement.LaunchApplication,
            Assert.Single(result.Plan.RequiredPermissions));
        Assert.Null(typeof(ApprovedAutomationPlan).GetProperty("OriginalUserText"));
        Assert.Null(typeof(ApprovedAutomationPlan).GetProperty("HumanReadableSummary"));
    }

    [Fact]
    public async Task ChangedProposalIdFailsClosed()
    {
        var proposal = await CreateReadyProposalAsync();

        var result = AutomationPlanApprovalService.Approve(
            proposal,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ApprovedAt);

        Assert.Equal(AutomationPlanApprovalStatus.ProposalChanged, result.Status);
        Assert.Null(result.Plan);
    }

    [Fact]
    public async Task MissingTriggerCannotBeApproved()
    {
        var provider = new DeterministicAutomationPlanProvider();
        var proposal = await provider.CreateProposalAsync(
            new AutomationIntentRequest("Open Notepad"),
            TestContext.Current.CancellationToken);

        var result = AutomationPlanApprovalService.Approve(
            proposal,
            proposal.ProposalId,
            Guid.NewGuid(),
            ApprovedAt);

        Assert.Equal(AutomationPlanApprovalStatus.MissingInformation, result.Status);
        Assert.Null(result.Plan);
    }

    [Fact]
    public void InvalidProviderPermissionsCannotBeApproved()
    {
        var proposal = new AutomationPlanProposal(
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

        var result = AutomationPlanApprovalService.Approve(
            proposal,
            proposal.ProposalId,
            Guid.NewGuid(),
            ApprovedAt);

        Assert.Equal(AutomationPlanApprovalStatus.InvalidProposal, result.Status);
        Assert.Null(result.Plan);
    }

    [Fact]
    public async Task WriteTransitionAppliesCreateAndExactReplayOnce()
    {
        var plan = await CreateApprovedPlanAsync();
        var operationId = Guid.NewGuid();
        var request = new AutomationPlanWriteRequest(plan, operationId, 0, ApprovedAt);

        var created = AutomationPlanWriteTransition.Evaluate(null, request);
        var replay = AutomationPlanWriteTransition.Evaluate(created.StoredPlan, request);

        Assert.Equal(AutomationPlanWriteStatus.Applied, created.Status);
        Assert.Equal(1, created.StoredPlan!.Revision);
        Assert.Equal(AutomationPlanWriteStatus.ExactReplay, replay.Status);
        Assert.Same(created.StoredPlan, replay.StoredPlan);
    }

    [Fact]
    public async Task WriteTransitionRejectsStaleAndConflictingReplay()
    {
        var plan = await CreateApprovedPlanAsync();
        var operationId = Guid.NewGuid();
        var created = AutomationPlanWriteTransition.Evaluate(
            null,
            new AutomationPlanWriteRequest(plan, operationId, 0, ApprovedAt));
        var stale = AutomationPlanWriteTransition.Evaluate(
            created.StoredPlan,
            new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, ApprovedAt.AddSeconds(1)));
        var changedPlan = new ApprovedAutomationPlan(
            plan.PlanId,
            plan.SourceProposalId,
            plan.Trigger,
            plan.Steps,
            plan.ExecutionPolicy,
            plan.RequiredPermissions,
            [],
            plan.ApprovedAtUtc.AddSeconds(1));
        var conflict = AutomationPlanWriteTransition.Evaluate(
            created.StoredPlan,
            new AutomationPlanWriteRequest(changedPlan, operationId, 0, ApprovedAt.AddSeconds(1)));

        Assert.Equal(AutomationPlanWriteStatus.StaleRevision, stale.Status);
        Assert.Equal(AutomationPlanWriteStatus.Conflict, conflict.Status);
        Assert.Same(created.StoredPlan, stale.StoredPlan);
        Assert.Same(created.StoredPlan, conflict.StoredPlan);
    }

    [Fact]
    public async Task WriteTransitionCreatesNextRevisionWithNewOperation()
    {
        var plan = await CreateApprovedPlanAsync();
        var created = AutomationPlanWriteTransition.Evaluate(
            null,
            new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, ApprovedAt));
        var updated = AutomationPlanWriteTransition.Evaluate(
            created.StoredPlan,
            new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 1, ApprovedAt.AddSeconds(1)));

        Assert.Equal(AutomationPlanWriteStatus.Applied, updated.Status);
        Assert.Equal(2, updated.StoredPlan!.Revision);
        Assert.Equal(1, updated.StoredPlan.LastExpectedRevision);
    }

    [Fact]
    public void WriteTransitionRejectsStructurallyInvalidManualPlan()
    {
        var invalid = new ApprovedAutomationPlan(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ApprovedAutomationPlanTrigger(AutomationPlanTriggerKind.ManualButton),
            [new ApprovedAutomationPlanStep(
                Guid.NewGuid(),
                AutomationPlanActionType.OpenNotepad,
                AutomationPlanRunMode.Sequential,
                10_000,
                [],
                null,
                null,
                null)],
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            [],
            [],
            ApprovedAt);

        Assert.Throws<ArgumentException>(() => AutomationPlanWriteTransition.Evaluate(
            null,
            new AutomationPlanWriteRequest(invalid, Guid.NewGuid(), 0, ApprovedAt)));
    }

    private static async Task<AutomationPlanProposal> CreateReadyProposalAsync()
    {
        var provider = new DeterministicAutomationPlanProvider();
        return await provider.CreateProposalAsync(
            new AutomationIntentRequest(
                "Open Notepad",
                new AutomationKeySelection("kbd_test", 0x4F, 0x61, false)),
            TestContext.Current.CancellationToken);
    }

    private static async Task<ApprovedAutomationPlan> CreateApprovedPlanAsync()
    {
        var proposal = await CreateReadyProposalAsync();
        return AutomationPlanApprovalService.Approve(
            proposal,
            proposal.ProposalId,
            Guid.NewGuid(),
            ApprovedAt).Plan!;
    }
}
