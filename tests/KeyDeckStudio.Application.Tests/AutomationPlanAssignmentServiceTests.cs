using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Bindings;

namespace KeyDeckStudio.Application.Tests;

public sealed class AutomationPlanAssignmentServiceTests
{
    [Fact]
    public async Task ExistingReviewedPlanCompilesAndWritesInertBinding()
    {
        var stored = StoredPlan(Plan(AutomationPlanTriggerKind.Press));
        var writer = new StubWriter(new AutomationPlanBindingWriteResult(
            AutomationPlanBindingWriteStatus.Applied,
            1));
        var service = Service(stored, writer);
        var request = Request(stored.Plan.PlanId, stored.Revision);

        var result = await service.AssignAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanAssignmentStatus.Assigned, result.Status);
        Assert.Equal(1, result.AssignmentRevision);
        Assert.Equal(request.BindingId, result.BindingId);
        Assert.Equal(1, writer.CallCount);
        Assert.Equal(stored.Plan.PlanId, writer.Request!.PlanId);
        Assert.Equal(stored.Revision, writer.Request.PlanRevision);
        Assert.Equal("kbd_test", writer.Request.Binding.DeviceId);
    }

    [Fact]
    public async Task MissingOrChangedPlanNeverCompilesOrWrites()
    {
        var writer = new StubWriter(new AutomationPlanBindingWriteResult(
            AutomationPlanBindingWriteStatus.Applied,
            1));
        var missing = Service(null, writer);
        var missingResult = await missing.AssignAsync(
            Request(Guid.NewGuid(), 1),
            TestContext.Current.CancellationToken);
        var stored = StoredPlan(Plan(AutomationPlanTriggerKind.Press));
        var changed = Service(stored, writer);
        var changedResult = await changed.AssignAsync(
            Request(stored.Plan.PlanId, stored.Revision + 1),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanAssignmentStatus.PlanNotFound, missingResult.Status);
        Assert.Equal(AutomationPlanAssignmentStatus.PlanRevisionConflict, changedResult.Status);
        Assert.Equal(0, writer.CallCount);
    }

    [Fact]
    public async Task UnsupportedTriggerFailsBeforeBindingWrite()
    {
        var stored = StoredPlan(Plan(AutomationPlanTriggerKind.Hold));
        var writer = new StubWriter(new AutomationPlanBindingWriteResult(
            AutomationPlanBindingWriteStatus.Applied,
            1));

        var result = await Service(stored, writer).AssignAsync(
            Request(stored.Plan.PlanId, stored.Revision),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanAssignmentStatus.UnsupportedTrigger, result.Status);
        Assert.Equal(0, writer.CallCount);
    }

    [Fact]
    public async Task MissingOpaqueResourceFailsBeforeBindingWrite()
    {
        var stored = StoredPlan(AudioPlan());
        var writer = new StubWriter(new AutomationPlanBindingWriteResult(
            AutomationPlanBindingWriteStatus.Applied,
            1));
        var service = new AutomationPlanAssignmentService(
            new StubPlanRepository(stored),
            new StubResolver(new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Stale,
                AutomationResourceKind.Audio)),
            writer);

        var result = await service.AssignAsync(
            Request(stored.Plan.PlanId, stored.Revision),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanAssignmentStatus.ResourceUnavailable, result.Status);
        Assert.Equal(0, writer.CallCount);
    }

    [Theory]
    [InlineData(AutomationPlanBindingWriteStatus.ExactReplay, AutomationPlanAssignmentStatus.ExactReplay)]
    [InlineData(AutomationPlanBindingWriteStatus.StaleRevision, AutomationPlanAssignmentStatus.AssignmentRevisionConflict)]
    [InlineData(AutomationPlanBindingWriteStatus.Conflict, AutomationPlanAssignmentStatus.AssignmentConflict)]
    public async Task WriterOutcomesMapWithoutExecution(
        AutomationPlanBindingWriteStatus writeStatus,
        AutomationPlanAssignmentStatus expected)
    {
        var stored = StoredPlan(Plan(AutomationPlanTriggerKind.Press));
        var writer = new StubWriter(new AutomationPlanBindingWriteResult(writeStatus, 4));

        var result = await Service(stored, writer).AssignAsync(
            Request(stored.Plan.PlanId, stored.Revision),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
        Assert.Equal(1, writer.CallCount);
    }

    [Fact]
    public async Task CallerCancellationPropagatesBeforeRepositoryRead()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var repository = new StubPlanRepository(StoredPlan(Plan(AutomationPlanTriggerKind.Press)));
        var service = new AutomationPlanAssignmentService(
            repository,
            new StubResolver(null),
            new StubWriter(new AutomationPlanBindingWriteResult(AutomationPlanBindingWriteStatus.Applied)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.AssignAsync(Request(Guid.NewGuid(), 1), cancellation.Token));
        Assert.Equal(0, repository.CallCount);
    }

    private static AutomationPlanAssignmentService Service(
        StoredAutomationPlan? stored,
        StubWriter writer) =>
        new(
            new StubPlanRepository(stored),
            new StubResolver(null),
            writer);

    private static AutomationPlanAssignmentRequest Request(Guid planId, int revision) =>
        new(planId, revision, Guid.NewGuid(), Guid.NewGuid(), 0);

    private static StoredAutomationPlan StoredPlan(ApprovedAutomationPlan plan) =>
        new(plan, 1, Guid.NewGuid(), 0, plan.ApprovedAtUtc);

    private static ApprovedAutomationPlan Plan(AutomationPlanTriggerKind triggerKind) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ApprovedAutomationPlanTrigger(triggerKind, "kbd_test", 0x4F, 0x61, false),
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
            [AutomationPermissionRequirement.LaunchApplication],
            [AutomationPlanWarning.ForegroundKeyNotSuppressed],
            new DateTimeOffset(2026, 7, 23, 10, 0, 0, TimeSpan.Zero));

    private static ApprovedAutomationPlan AudioPlan() =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ApprovedAutomationPlanTrigger(
                AutomationPlanTriggerKind.Press,
                "kbd_test",
                0x4F,
                0x61,
                false),
            [new ApprovedAutomationPlanStep(
                Guid.NewGuid(),
                AutomationPlanActionType.PlayAudio,
                AutomationPlanRunMode.Sequential,
                10_000,
                [],
                null,
                null,
                mediaReferenceId: "aud_11111111111111111111111111111111")],
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            [AutomationPermissionRequirement.ReadLocalAudio],
            [AutomationPlanWarning.ForegroundKeyNotSuppressed],
            new DateTimeOffset(2026, 7, 23, 10, 0, 0, TimeSpan.Zero));

    private sealed class StubPlanRepository(StoredAutomationPlan? stored) : IAutomationPlanRepository
    {
        internal int CallCount { get; private set; }

        public Task<StoredAutomationPlan?> GetAsync(Guid planId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(stored);
        }

        public Task<AutomationPlanWriteDecision> SaveAsync(
            AutomationPlanWriteRequest request,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class StubResolver(AutomationResourceResolution? resolution)
        : IAutomationResourceResolver
    {
        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(resolution ?? throw new InvalidOperationException());
        }
    }

    private sealed class StubWriter(AutomationPlanBindingWriteResult result)
        : IAutomationPlanBindingWriter
    {
        internal int CallCount { get; private set; }

        internal AutomationPlanBindingWriteRequest? Request { get; private set; }

        public Task<AutomationPlanBindingWriteResult> WriteAsync(
            AutomationPlanBindingWriteRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            Request = request;
            return Task.FromResult(result);
        }
    }
}
