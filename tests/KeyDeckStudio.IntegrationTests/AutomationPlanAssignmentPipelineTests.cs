using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationPlanAssignmentPipelineTests
{
    [Fact]
    public async Task StoredApprovedPlanAssignsPromotesAndReplaysAsOneLiveBinding()
    {
        await WithDatabaseAsync(async factory =>
        {
            var plan = Plan(AutomationPlanActionType.OpenNotepad, "kbd_pipeline_phase1");
            var planRepository = new AutomationPlanRepository(factory);
            var saved = await planRepository.SaveAsync(
                new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, DateTimeOffset.UtcNow),
                TestContext.Current.CancellationToken);
            var drafts = new AutomationPlanBindingDraftWriter(factory);
            var bindingId = Guid.NewGuid();
            var assigned = await new AutomationPlanAssignmentService(
                planRepository,
                new StubResolver(null),
                drafts).AssignAsync(
                    new AutomationPlanAssignmentRequest(
                        plan.PlanId,
                        saved.StoredPlan!.Revision,
                        bindingId,
                        Guid.NewGuid(),
                        0),
                    TestContext.Current.CancellationToken);
            var promotion = new AutomationPlanBindingPromotionService(
                drafts,
                planRepository,
                new StubResolver(null),
                new AutomationPlanLiveBindingWriter(factory));
            var promotionRequest = new AutomationPlanBindingPromotionRequest(
                bindingId,
                assigned.AssignmentRevision!.Value,
                saved.StoredPlan.Revision,
                Guid.NewGuid());
            var promoted = await promotion.PromoteAsync(
                promotionRequest,
                TestContext.Current.CancellationToken);
            var replay = await promotion.PromoteAsync(
                promotionRequest,
                TestContext.Current.CancellationToken);
            var live = await new BindingRepository(factory).GetForDeviceAsync(
                "kbd_pipeline_phase1",
                10,
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanWriteStatus.Applied, saved.Status);
            Assert.Equal(AutomationPlanAssignmentStatus.Assigned, assigned.Status);
            Assert.Equal(AutomationPlanBindingPromotionStatus.Promoted, promoted.Status);
            Assert.Equal(AutomationPlanBindingPromotionStatus.ExactReplay, replay.Status);
            Assert.Equal(bindingId, Assert.Single(live).Id);
        });
    }

    [Fact]
    public async Task ControlledVideoPlanRemainsDraftOnlyUnderPhase1Runtime()
    {
        await WithDatabaseAsync(async factory =>
        {
            var referenceId = $"vid_{new string('b', 32)}";
            var plan = Plan(AutomationPlanActionType.PlayVideo, "kbd_pipeline_video", referenceId);
            var planRepository = new AutomationPlanRepository(factory);
            var saved = await planRepository.SaveAsync(
                new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, DateTimeOffset.UtcNow),
                TestContext.Current.CancellationToken);
            var resolver = new StubResolver(new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Resolved,
                AutomationResourceKind.Video,
                @"C:\KeyDeckStudio\controlled\video.mp4"));
            var drafts = new AutomationPlanBindingDraftWriter(factory);
            var bindingId = Guid.NewGuid();
            var assigned = await new AutomationPlanAssignmentService(
                planRepository,
                resolver,
                drafts).AssignAsync(
                    new AutomationPlanAssignmentRequest(
                        plan.PlanId,
                        saved.StoredPlan!.Revision,
                        bindingId,
                        Guid.NewGuid(),
                        0),
                    TestContext.Current.CancellationToken);
            var promoted = await new AutomationPlanBindingPromotionService(
                drafts,
                planRepository,
                resolver,
                new AutomationPlanLiveBindingWriter(factory)).PromoteAsync(
                    new AutomationPlanBindingPromotionRequest(
                        bindingId,
                        assigned.AssignmentRevision!.Value,
                        saved.StoredPlan.Revision,
                        Guid.NewGuid()),
                    TestContext.Current.CancellationToken);
            var live = await new BindingRepository(factory).GetForDeviceAsync(
                "kbd_pipeline_video",
                10,
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanAssignmentStatus.Assigned, assigned.Status);
            Assert.Equal(AutomationPlanBindingPromotionStatus.RequiresRuntimeUpgrade, promoted.Status);
            Assert.Empty(live);
            Assert.NotNull(await drafts.GetAsync(bindingId, TestContext.Current.CancellationToken));
        });
    }

    private static ApprovedAutomationPlan Plan(
        AutomationPlanActionType actionType,
        string deviceId,
        string? mediaReferenceId = null) => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ApprovedAutomationPlanTrigger(
                AutomationPlanTriggerKind.Press,
                deviceId,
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
            new DateTimeOffset(2026, 7, 23, 14, 0, 0, TimeSpan.Zero));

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

    private static async Task WithDatabaseAsync(Func<KeyDeckDbContextFactory, Task> test)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);
            await test(factory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }
}
