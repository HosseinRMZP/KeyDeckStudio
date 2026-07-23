using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationPlanPersistenceTests
{
    private static readonly DateTimeOffset ApprovedAt =
        new(2026, 7, 23, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ApprovedPlanSurvivesRestartWithoutRawPrompt()
    {
        await WithDatabaseAsync(async factory =>
        {
            var plan = await CreateApprovedPlanAsync("بنویس: متن خصوصی آزمایشی");
            var request = new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, ApprovedAt);
            var created = await new AutomationPlanRepository(factory).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

            var restarted = new AutomationPlanRepository(
                new KeyDeckDbContextFactory(new DataPathResolver()));
            var restored = await restarted.GetAsync(plan.PlanId, TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanWriteStatus.Applied, created.Status);
            Assert.Equal(1, restored!.Revision);
            Assert.Equal(plan.SourceProposalId, restored.Plan.SourceProposalId);
            Assert.Equal("خصوصی آزمایشی", Assert.Single(restored.Plan.Steps).TextValue);

            await using var context = factory.CreateDbContext();
            var payload = await context.Database.SqlQueryRaw<string>(
                "SELECT PayloadJson AS Value FROM AutomationPlans WHERE Id = {0}",
                plan.PlanId).SingleAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain("بنویس:", payload, StringComparison.Ordinal);
            Assert.DoesNotContain("OriginalUserText", payload, StringComparison.Ordinal);
            Assert.DoesNotContain("HumanReadableSummary", payload, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task RepositoryPreservesReplayStaleAndConflictSemantics()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new AutomationPlanRepository(factory);
            var plan = await CreateApprovedPlanAsync("Open Notepad");
            var operationId = Guid.NewGuid();
            var request = new AutomationPlanWriteRequest(plan, operationId, 0, ApprovedAt);

            var created = await repository.SaveAsync(request, TestContext.Current.CancellationToken);
            var replay = await repository.SaveAsync(request, TestContext.Current.CancellationToken);
            var stale = await repository.SaveAsync(
                new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, ApprovedAt.AddSeconds(1)),
                TestContext.Current.CancellationToken);
            var changed = new ApprovedAutomationPlan(
                plan.PlanId,
                plan.SourceProposalId,
                plan.Trigger,
                plan.Steps,
                plan.ExecutionPolicy,
                plan.RequiredPermissions,
                [],
                plan.ApprovedAtUtc.AddSeconds(1));
            var conflict = await repository.SaveAsync(
                new AutomationPlanWriteRequest(changed, operationId, 0, ApprovedAt.AddSeconds(1)),
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanWriteStatus.Applied, created.Status);
            Assert.Equal(AutomationPlanWriteStatus.ExactReplay, replay.Status);
            Assert.Equal(AutomationPlanWriteStatus.StaleRevision, stale.Status);
            Assert.Equal(AutomationPlanWriteStatus.Conflict, conflict.Status);
            Assert.Equal(1, (await repository.GetAsync(
                plan.PlanId,
                TestContext.Current.CancellationToken))!.Revision);
        });
    }

    [Fact]
    public async Task CorruptPayloadIsRejectedOnLoad()
    {
        await WithDatabaseAsync(async factory =>
        {
            var plan = await CreateApprovedPlanAsync("Open Notepad");
            var repository = new AutomationPlanRepository(factory);
            _ = await repository.SaveAsync(
                new AutomationPlanWriteRequest(plan, Guid.NewGuid(), 0, ApprovedAt),
                TestContext.Current.CancellationToken);
            await using (var context = factory.CreateDbContext())
            {
                var corruptPayload = "{\"Unknown\":true}";
                _ = await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE AutomationPlans SET PayloadJson = {corruptPayload} WHERE Id = {plan.PlanId}");
            }

            var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
                repository.GetAsync(plan.PlanId, TestContext.Current.CancellationToken));
            Assert.Contains("automation plan", exception.Message, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task AdditiveMigrationPreservesExistingPhaseOneBinding()
    {
        await WithDatabaseAsync(async factory =>
        {
            var binding = new KeyBinding(
                Guid.NewGuid(),
                "kbd_migration_test",
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
                LaunchApplicationAction.CreateNotepad());
            await new BindingRepository(factory).UpsertAsync(binding, TestContext.Current.CancellationToken);

            await using (var previousSchema = factory.CreateDbContext())
            {
                _ = await previousSchema.Database.ExecuteSqlRawAsync(
                    "DROP TABLE AutomationPlans; DELETE FROM __EFMigrationsHistory " +
                    "WHERE MigrationId = '202607230002_AddApprovedAutomationPlans';",
                    TestContext.Current.CancellationToken);
            }

            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);

            var restored = await new BindingRepository(factory).GetForDeviceAsync(
                binding.DeviceId,
                10,
                TestContext.Current.CancellationToken);
            Assert.Equal(binding.Id, Assert.Single(restored).Id);
            await using var currentContext = factory.CreateDbContext();
            Assert.Contains(
                "202607230002_AddApprovedAutomationPlans",
                await currentContext.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        });
    }

    private static async Task<ApprovedAutomationPlan> CreateApprovedPlanAsync(string prompt)
    {
        var provider = new DeterministicAutomationPlanProvider();
        var proposal = await provider.CreateProposalAsync(
            new AutomationIntentRequest(
                prompt,
                new AutomationKeySelection("kbd_test", 0x4F, 0x61, false)),
            TestContext.Current.CancellationToken);
        return AutomationPlanApprovalService.Approve(
            proposal,
            proposal.ProposalId,
            Guid.NewGuid(),
            ApprovedAt).Plan!;
    }

    private static async Task WithDatabaseAsync(
        Func<KeyDeckDbContextFactory, Task> test,
        bool initialize = true)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            if (initialize)
            {
                await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);
            }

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
