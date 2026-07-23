using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Tests;

public sealed class AutomationPlanBindingPromotionServiceTests
{
    [Fact]
    public async Task ExactCompatibleDraftDelegatesOneLiveWrite()
    {
        var plan = Plan(AutomationPlanActionType.OpenNotepad);
        var draft = Draft(plan, LaunchApplicationAction.CreateNotepad());
        var writer = new StubLiveWriter(AutomationPlanLiveBindingWriteStatus.Applied);

        var result = await Service(draft, Stored(plan), writer).PromoteAsync(
            Request(draft),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanBindingPromotionStatus.Promoted, result.Status);
        Assert.Equal(1, writer.CallCount);
        Assert.Same(draft.Binding, writer.Binding);
    }

    [Fact]
    public async Task MissingOrStaleDraftStopsBeforePlanRead()
    {
        var plan = Plan(AutomationPlanActionType.OpenNotepad);
        var writer = new StubLiveWriter(AutomationPlanLiveBindingWriteStatus.Applied);
        var missingPlanRepository = new StubPlanRepository(Stored(plan));
        var missingService = new AutomationPlanBindingPromotionService(
            new StubDraftReader(null),
            missingPlanRepository,
            new StubResolver(null),
            writer);
        var missing = await missingService.PromoteAsync(
            new AutomationPlanBindingPromotionRequest(Guid.NewGuid(), 1, 1, Guid.NewGuid()),
            TestContext.Current.CancellationToken);
        var draft = Draft(plan, LaunchApplicationAction.CreateNotepad());
        var stalePlanRepository = new StubPlanRepository(Stored(plan));
        var stale = await new AutomationPlanBindingPromotionService(
            new StubDraftReader(draft),
            stalePlanRepository,
            new StubResolver(null),
            writer).PromoteAsync(
                Request(draft) with { ExpectedAssignmentRevision = 2 },
                TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanBindingPromotionStatus.DraftNotFound, missing.Status);
        Assert.Equal(AutomationPlanBindingPromotionStatus.DraftRevisionConflict, stale.Status);
        Assert.Equal(0, missingPlanRepository.CallCount);
        Assert.Equal(0, stalePlanRepository.CallCount);
        Assert.Equal(0, writer.CallCount);
    }

    [Fact]
    public async Task MissingOrChangedPlanStopsBeforeLiveWrite()
    {
        var plan = Plan(AutomationPlanActionType.OpenNotepad);
        var draft = Draft(plan, LaunchApplicationAction.CreateNotepad());
        var writer = new StubLiveWriter(AutomationPlanLiveBindingWriteStatus.Applied);
        var missing = await Service(draft, null, writer).PromoteAsync(
            Request(draft),
            TestContext.Current.CancellationToken);
        var changed = await Service(draft, Stored(plan) with { Revision = 2 }, writer).PromoteAsync(
            Request(draft),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanBindingPromotionStatus.PlanNotFound, missing.Status);
        Assert.Equal(AutomationPlanBindingPromotionStatus.PlanRevisionConflict, changed.Status);
        Assert.Equal(0, writer.CallCount);
    }

    [Fact]
    public async Task DraftMustExactlyMatchFreshCompilation()
    {
        var plan = Plan(AutomationPlanActionType.OpenNotepad);
        var draft = Draft(plan, new InsertTextAction("different"));
        var writer = new StubLiveWriter(AutomationPlanLiveBindingWriteStatus.Applied);

        var result = await Service(draft, Stored(plan), writer).PromoteAsync(
            Request(draft),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanBindingPromotionStatus.DraftPlanMismatch, result.Status);
        Assert.Equal(0, writer.CallCount);
    }

    [Fact]
    public async Task ControlledVideoDraftIsNotPromotedThroughPhase1Writer()
    {
        var plan = Plan(AutomationPlanActionType.PlayVideo, $"vid_{new string('a', 32)}");
        var draft = Draft(plan, new PlayVideoAction(plan.Steps[0].MediaReferenceId!));
        var writer = new StubLiveWriter(AutomationPlanLiveBindingWriteStatus.Applied);
        var service = new AutomationPlanBindingPromotionService(
            new StubDraftReader(draft),
            new StubPlanRepository(Stored(plan)),
            new StubResolver(new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Resolved,
                AutomationResourceKind.Video,
                @"C:\KeyDeckStudio\controlled\video.mp4")),
            writer);

        var result = await service.PromoteAsync(Request(draft), TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanBindingPromotionStatus.RequiresRuntimeUpgrade, result.Status);
        Assert.Equal(0, writer.CallCount);
    }

    [Theory]
    [InlineData(AutomationPlanLiveBindingWriteStatus.ExactReplay, AutomationPlanBindingPromotionStatus.ExactReplay)]
    [InlineData(AutomationPlanLiveBindingWriteStatus.Conflict, AutomationPlanBindingPromotionStatus.LiveWriteConflict)]
    [InlineData(AutomationPlanLiveBindingWriteStatus.Rejected, AutomationPlanBindingPromotionStatus.LiveWriteRejected)]
    public async Task LiveWriterOutcomesRemainClosed(
        AutomationPlanLiveBindingWriteStatus writerStatus,
        AutomationPlanBindingPromotionStatus expected)
    {
        var plan = Plan(AutomationPlanActionType.OpenNotepad);
        var draft = Draft(plan, LaunchApplicationAction.CreateNotepad());

        var result = await Service(draft, Stored(plan), new StubLiveWriter(writerStatus)).PromoteAsync(
            Request(draft),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
    }

    private static AutomationPlanBindingPromotionService Service(
        StoredAutomationPlanBindingDraft? draft,
        StoredAutomationPlan? plan,
        StubLiveWriter writer) => new(
            new StubDraftReader(draft),
            new StubPlanRepository(plan),
            new StubResolver(null),
            writer);

    private static AutomationPlanBindingPromotionRequest Request(StoredAutomationPlanBindingDraft draft) =>
        new(draft.Binding.Id, draft.AssignmentRevision, draft.PlanRevision, Guid.NewGuid());

    private static StoredAutomationPlan Stored(ApprovedAutomationPlan plan) =>
        new(plan, 1, Guid.NewGuid(), 0, plan.ApprovedAtUtc);

    private static StoredAutomationPlanBindingDraft Draft(
        ApprovedAutomationPlan plan,
        BindingAction action) => new(
            plan.PlanId,
            1,
            new KeyBinding(
                Guid.NewGuid(),
                plan.Trigger.DeviceId!,
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
                action),
            1,
            plan.ApprovedAtUtc);

    private static ApprovedAutomationPlan Plan(
        AutomationPlanActionType actionType,
        string? mediaReferenceId = null) => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ApprovedAutomationPlanTrigger(
                AutomationPlanTriggerKind.Press,
                "kbd_promotion",
                0x4F,
                0x61,
                false),
            [new ApprovedAutomationPlanStep(
                Guid.NewGuid(),
                actionType,
                AutomationPlanRunMode.Sequential,
                10_000,
                [],
                null,
                null,
                mediaReferenceId)],
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            actionType == AutomationPlanActionType.PlayVideo
                ? [AutomationPermissionRequirement.ReadLocalVideo]
                : [AutomationPermissionRequirement.LaunchApplication],
            [AutomationPlanWarning.ForegroundKeyNotSuppressed],
            new DateTimeOffset(2026, 7, 23, 12, 0, 0, TimeSpan.Zero));

    private sealed class StubDraftReader(StoredAutomationPlanBindingDraft? draft)
        : IAutomationPlanBindingDraftReader
    {
        public Task<StoredAutomationPlanBindingDraft?> GetAsync(
            Guid bindingId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(draft);
        }
    }

    private sealed class StubPlanRepository(StoredAutomationPlan? plan) : IAutomationPlanRepository
    {
        internal int CallCount { get; private set; }

        public Task<StoredAutomationPlan?> GetAsync(Guid planId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(plan);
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

    private sealed class StubLiveWriter(AutomationPlanLiveBindingWriteStatus status)
        : IAutomationPlanLiveBindingWriter
    {
        internal int CallCount { get; private set; }

        internal KeyBinding? Binding { get; private set; }

        public Task<AutomationPlanLiveBindingWriteResult> WriteAsync(
            KeyBinding binding,
            Guid operationId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            Binding = binding;
            return Task.FromResult(new AutomationPlanLiveBindingWriteResult(status));
        }
    }
}
