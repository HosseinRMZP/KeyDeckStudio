using System.Globalization;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationPlanLiveBindingWriterTests
{
    [Fact]
    public async Task CompatibleWriteAndExactReplaySurviveRestart()
    {
        await WithDatabaseAsync(async factory =>
        {
            var binding = Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad());
            var operationId = Guid.NewGuid();
            var applied = await new AutomationPlanLiveBindingWriter(factory).WriteAsync(
                binding,
                operationId,
                TestContext.Current.CancellationToken);
            var replay = await new AutomationPlanLiveBindingWriter(
                new KeyDeckDbContextFactory(new DataPathResolver())).WriteAsync(
                    binding,
                    operationId,
                    TestContext.Current.CancellationToken);
            var restored = await new BindingRepository(factory).GetForDeviceAsync(
                binding.DeviceId,
                10,
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanLiveBindingWriteStatus.Applied, applied.Status);
            Assert.Equal(AutomationPlanLiveBindingWriteStatus.ExactReplay, replay.Status);
            Assert.Equal(binding.Id, Assert.Single(restored).Id);
        });
    }

    [Fact]
    public async Task ReusedOperationWithDifferentBindingConflictsWithoutMutation()
    {
        await WithDatabaseAsync(async factory =>
        {
            var id = Guid.NewGuid();
            var operationId = Guid.NewGuid();
            var writer = new AutomationPlanLiveBindingWriter(factory);
            _ = await writer.WriteAsync(
                Binding(id, LaunchApplicationAction.CreateNotepad()),
                operationId,
                TestContext.Current.CancellationToken);

            var conflict = await writer.WriteAsync(
                Binding(id, new InsertTextAction("must not replace")),
                operationId,
                TestContext.Current.CancellationToken);
            var restored = Assert.Single(await new BindingRepository(factory).GetForDeviceAsync(
                "kbd_live_promotion",
                10,
                TestContext.Current.CancellationToken));

            Assert.Equal(AutomationPlanLiveBindingWriteStatus.Conflict, conflict.Status);
            Assert.IsType<LaunchApplicationAction>(restored.Action);
        });
    }

    [Fact]
    public async Task MediaRuntimeBindingIsRejectedBeforeDatabaseMutation()
    {
        await WithDatabaseAsync(async factory =>
        {
            var result = await new AutomationPlanLiveBindingWriter(factory).WriteAsync(
                Binding(Guid.NewGuid(), new PlayVideoAction($"vid_{new string('a', 32)}")),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken);

            Assert.Equal(AutomationPlanLiveBindingWriteStatus.Rejected, result.Status);
            Assert.Empty(await new BindingRepository(factory).GetForDeviceAsync(
                "kbd_live_promotion",
                10,
                TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task CorruptReceiptFailsClosed()
    {
        await WithDatabaseAsync(async factory =>
        {
            var binding = Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad());
            var operationId = Guid.NewGuid();
            var writer = new AutomationPlanLiveBindingWriter(factory);
            _ = await writer.WriteAsync(binding, operationId, TestContext.Current.CancellationToken);
            await using (var context = factory.CreateDbContext())
            {
                var corrupt = new string('g', 64);
                _ = await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE AutomationPlanBindingPromotionReceipts SET BindingFingerprint = {corrupt} WHERE OperationId = {operationId}");
            }

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                writer.WriteAsync(binding, operationId, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task ReceiptHistoryIsBoundedPerBinding()
    {
        const int maximumReceiptsPerBinding = 128;
        await WithDatabaseAsync(async factory =>
        {
            var binding = Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad());
            var writer = new AutomationPlanLiveBindingWriter(factory);
            for (var index = 0; index < maximumReceiptsPerBinding + 3; index++)
            {
                var result = await writer.WriteAsync(
                    binding,
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(AutomationPlanLiveBindingWriteStatus.Applied, result.Status);
            }

            await using var context = factory.CreateDbContext();
            await context.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM AutomationPlanBindingPromotionReceipts WHERE BindingId = $id";
            _ = command.Parameters.Add(new SqliteParameter("$id", binding.Id));
            var count = Convert.ToInt32(
                await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
                CultureInfo.InvariantCulture);
            Assert.Equal(maximumReceiptsPerBinding, count);
        });
    }

    [Fact]
    public async Task AdditiveReceiptMigrationPreservesExistingLiveBinding()
    {
        await WithDatabaseAsync(async factory =>
        {
            var binding = Binding(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad());
            await new BindingRepository(factory).UpsertAsync(binding, TestContext.Current.CancellationToken);
            await using (var previousSchema = factory.CreateDbContext())
            {
                _ = await previousSchema.Database.ExecuteSqlRawAsync(
                    "DROP TABLE AutomationPlanBindingPromotionReceipts; DELETE FROM __EFMigrationsHistory " +
                    "WHERE MigrationId = '202607230005_AddAutomationPlanBindingPromotionReceipts';",
                    TestContext.Current.CancellationToken);
            }

            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);

            var restored = await new BindingRepository(factory).GetForDeviceAsync(
                binding.DeviceId,
                10,
                TestContext.Current.CancellationToken);
            Assert.Equal(binding.Id, Assert.Single(restored).Id);
            await using var current = factory.CreateDbContext();
            Assert.Contains(
                "202607230005_AddAutomationPlanBindingPromotionReceipts",
                await current.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        });
    }

    private static KeyBinding Binding(Guid id, BindingAction action) => new(
        id,
        "kbd_live_promotion",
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
