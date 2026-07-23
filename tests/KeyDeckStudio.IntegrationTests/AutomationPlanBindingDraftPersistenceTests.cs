using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationPlanBindingDraftPersistenceTests
{
    [Fact]
    public async Task DraftWritePersistsReplayAndOptimisticUpdateAcrossRestart()
    {
        await WithDatabaseAsync(async factory =>
        {
            var bindingId = Guid.NewGuid();
            var initial = Request(Binding(bindingId, LaunchApplicationAction.CreateNotepad()), 0);
            var writer = new AutomationPlanBindingDraftWriter(factory);

            var created = await writer.WriteAsync(initial, TestContext.Current.CancellationToken);
            var replay = await new AutomationPlanBindingDraftWriter(
                new KeyDeckDbContextFactory(new DataPathResolver())).WriteAsync(
                    initial,
                    TestContext.Current.CancellationToken);
            var updatedRequest = Request(
                Binding(bindingId, new InsertTextAction("reviewed text", eraseTriggerCharacter: true)),
                1);
            var updated = await writer.WriteAsync(updatedRequest, TestContext.Current.CancellationToken);
            var restored = await new AutomationPlanBindingDraftWriter(
                new KeyDeckDbContextFactory(new DataPathResolver())).GetAsync(
                    bindingId,
                    TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanBindingWriteStatus.Applied, created.Status);
            Assert.Equal(1, created.AssignmentRevision);
            Assert.Equal(AutomationPlanBindingWriteStatus.ExactReplay, replay.Status);
            Assert.Equal(1, replay.AssignmentRevision);
            Assert.Equal(AutomationPlanBindingWriteStatus.Applied, updated.Status);
            Assert.Equal(2, updated.AssignmentRevision);
            Assert.Equal(updatedRequest.PlanId, restored!.PlanId);
            Assert.Equal(2, restored.AssignmentRevision);
            Assert.IsType<InsertTextAction>(restored.Binding.Action);
        });
    }

    [Fact]
    public async Task StaleAndConflictingOperationReuseFailClosed()
    {
        await WithDatabaseAsync(async factory =>
        {
            var writer = new AutomationPlanBindingDraftWriter(factory);
            var initial = Request(Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()), 0);
            _ = await writer.WriteAsync(initial, TestContext.Current.CancellationToken);

            var stale = await writer.WriteAsync(
                initial with { OperationId = Guid.NewGuid(), ExpectedAssignmentRevision = 0 },
                TestContext.Current.CancellationToken);
            var conflictingReplay = await writer.WriteAsync(
                initial with
                {
                    Binding = Binding(initial.Binding.Id, new InsertTextAction("different")),
                },
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanBindingWriteStatus.StaleRevision, stale.Status);
            Assert.Equal(AutomationPlanBindingWriteStatus.Conflict, conflictingReplay.Status);
        });
    }

    [Fact]
    public async Task AnotherDraftForSamePhysicalKeyConflicts()
    {
        await WithDatabaseAsync(async factory =>
        {
            var writer = new AutomationPlanBindingDraftWriter(factory);
            var first = Request(Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()), 0);
            var second = Request(Binding(Guid.NewGuid(), new InsertTextAction("other")), 0);

            _ = await writer.WriteAsync(first, TestContext.Current.CancellationToken);
            var result = await writer.WriteAsync(second, TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanBindingWriteStatus.Conflict, result.Status);
        });
    }

    [Fact]
    public async Task CompletionAwareMediaSequenceRoundTripsThroughStrictReplay()
    {
        await WithDatabaseAsync(async factory =>
        {
            var action = new SequenceAction(
            [
                new PlayAudioAction(@"C:\KeyDeckStudio\controlled\audio.wav"),
                new WaitForMediaCompletionAction(30_000),
            ]);
            var request = Request(Binding(Guid.NewGuid(), action), 0);
            var writer = new AutomationPlanBindingDraftWriter(factory);

            var created = await writer.WriteAsync(request, TestContext.Current.CancellationToken);
            var replay = await writer.WriteAsync(request, TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanBindingWriteStatus.Applied, created.Status);
            Assert.Equal(AutomationPlanBindingWriteStatus.ExactReplay, replay.Status);
        });
    }

    [Fact]
    public async Task CorruptStoredPayloadIsRejectedBeforeReplayDecision()
    {
        await WithDatabaseAsync(async factory =>
        {
            var writer = new AutomationPlanBindingDraftWriter(factory);
            var request = Request(Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()), 0);
            _ = await writer.WriteAsync(request, TestContext.Current.CancellationToken);
            await using (var context = factory.CreateDbContext())
            {
                const string corrupt = "{\"Unknown\":true}";
                _ = await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE AutomationPlanBindingDrafts SET PayloadJson = {corrupt} WHERE Id = {request.Binding.Id}");
            }

            var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
                writer.GetAsync(request.Binding.Id, TestContext.Current.CancellationToken));
            Assert.Contains("binding draft", exception.Message, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task AdditiveDraftMigrationPreservesExistingLiveBinding()
    {
        await WithDatabaseAsync(async factory =>
        {
            var live = Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad());
            await new BindingRepository(factory).UpsertAsync(live, TestContext.Current.CancellationToken);
            await using (var previousSchema = factory.CreateDbContext())
            {
                _ = await previousSchema.Database.ExecuteSqlRawAsync(
                    "DROP TABLE AutomationPlanBindingDrafts; DELETE FROM __EFMigrationsHistory " +
                    "WHERE MigrationId = '202607230004_AddAutomationPlanBindingDrafts';",
                    TestContext.Current.CancellationToken);
            }

            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);

            var restored = await new BindingRepository(factory).GetForDeviceAsync(
                live.DeviceId,
                10,
                TestContext.Current.CancellationToken);
            Assert.Equal(live.Id, Assert.Single(restored).Id);
            await using var current = factory.CreateDbContext();
            Assert.Contains(
                "202607230004_AddAutomationPlanBindingDrafts",
                await current.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        });
    }

    private static AutomationPlanBindingWriteRequest Request(KeyBinding binding, int expectedRevision) =>
        new(Guid.NewGuid(), 1, binding, Guid.NewGuid(), expectedRevision);

    private static KeyBinding Binding(Guid id, BindingAction action) =>
        new(
            id,
            "kbd_assignment_draft",
            new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
            action);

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
