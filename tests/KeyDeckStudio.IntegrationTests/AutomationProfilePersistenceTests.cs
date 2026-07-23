using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationProfilePersistenceTests
{
    [Fact]
    public async Task FreshDatabaseContainsSelectedDefaultProfileAndLayer()
    {
        await WithDatabaseAsync(async factory =>
        {
            var catalog = await new AutomationProfileRepository(factory)
                .GetAllAsync(TestContext.Current.CancellationToken);

            var profile = Assert.Single(catalog.Profiles);
            var layer = Assert.Single(profile.Layers);
            Assert.Equal(profile.Id, catalog.SelectedProfileId);
            Assert.Equal(layer.Id, profile.DefaultLayerId);
            Assert.Equal(layer.Id, profile.ActiveLayerId);
            Assert.Empty(layer.Bindings);
        });
    }

    [Fact]
    public async Task SwitchingLayersIsRevisionCheckedAndBindingsStayIsolated()
    {
        await WithDatabaseAsync(async factory =>
        {
            var profiles = new AutomationProfileRepository(factory);
            var bindings = new BindingRepository(factory);
            var initial = Assert.Single((await profiles.GetAllAsync(TestContext.Current.CancellationToken)).Profiles);
            var created = await profiles.CreateLayerAsync(
                initial.Id, "Gaming", initial.Revision, TestContext.Current.CancellationToken);
            Assert.Equal(AutomationProfileWriteStatus.Succeeded, created.Status);
            var withGaming = Assert.Single(created.Catalog.Profiles);
            var gaming = Assert.Single(withGaming.Layers, layer => layer.Name == "Gaming");

            var primaryBinding = Binding(0x4F);
            await bindings.UpsertAsync(primaryBinding, TestContext.Current.CancellationToken);
            var switched = await profiles.SwitchLayerAsync(
                withGaming.Id, gaming.Id, withGaming.Revision, TestContext.Current.CancellationToken);
            Assert.Equal(AutomationProfileWriteStatus.Succeeded, switched.Status);
            Assert.Empty(await bindings.GetForDeviceAsync("kbd_profile_test", 10, TestContext.Current.CancellationToken));

            var gamingBinding = Binding(0x50);
            await bindings.UpsertAsync(gamingBinding, TestContext.Current.CancellationToken);
            Assert.Equal(
                gamingBinding.Id,
                Assert.Single(await bindings.GetForDeviceAsync(
                    "kbd_profile_test", 10, TestContext.Current.CancellationToken)).Id);
            Assert.False(await bindings.DeleteAsync(primaryBinding.Id, TestContext.Current.CancellationToken));

            var current = Assert.Single(switched.Catalog.Profiles);
            var stale = await profiles.SwitchLayerAsync(
                current.Id, current.DefaultLayerId, expectedRevision: initial.Revision,
                TestContext.Current.CancellationToken);
            Assert.Equal(AutomationProfileWriteStatus.RevisionConflict, stale.Status);
            var back = await profiles.SwitchLayerAsync(
                current.Id, current.DefaultLayerId, current.Revision, TestContext.Current.CancellationToken);
            Assert.Equal(primaryBinding.Id, Assert.Single(await bindings.GetForDeviceAsync(
                "kbd_profile_test", 10, TestContext.Current.CancellationToken)).Id);
            Assert.Equal(AutomationProfileWriteStatus.Succeeded, back.Status);
        });
    }

    [Fact]
    public async Task ProfileAndLayerLifecycleIsRevisionCheckedAndProtectsFinalDefaults()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new AutomationProfileRepository(factory);
            var original = Assert.Single((await repository.GetAllAsync(TestContext.Current.CancellationToken)).Profiles);

            var created = await repository.CreateProfileAsync("Work", TestContext.Current.CancellationToken);
            Assert.Equal(AutomationProfileWriteStatus.Succeeded, created.Status);
            var work = Assert.Single(created.Catalog.Profiles, profile => profile.Name == "Work");
            Assert.Equal(work.Id, created.Catalog.SelectedProfileId);

            var renamed = await repository.RenameProfileAsync(
                work.Id, "Focused", work.Revision, TestContext.Current.CancellationToken);
            var focused = Assert.Single(renamed.Catalog.Profiles, profile => profile.Id == work.Id);
            Assert.Equal("Focused", focused.Name);
            var withLayer = await repository.CreateLayerAsync(
                focused.Id, "Gaming", focused.Revision, TestContext.Current.CancellationToken);
            focused = Assert.Single(withLayer.Catalog.Profiles, profile => profile.Id == work.Id);
            var gaming = Assert.Single(focused.Layers, layer => layer.Name == "Gaming");

            var layerRenamed = await repository.RenameLayerAsync(
                focused.Id, gaming.Id, "Streaming", focused.Revision, TestContext.Current.CancellationToken);
            focused = Assert.Single(layerRenamed.Catalog.Profiles, profile => profile.Id == work.Id);
            var streaming = Assert.Single(focused.Layers, layer => layer.Name == "Streaming");
            var layerDeleted = await repository.DeleteLayerAsync(
                focused.Id, streaming.Id, focused.Revision, TestContext.Current.CancellationToken);
            focused = Assert.Single(layerDeleted.Catalog.Profiles, profile => profile.Id == work.Id);
            Assert.Single(focused.Layers);

            var deleted = await repository.DeleteProfileAsync(
                focused.Id, focused.Revision, TestContext.Current.CancellationToken);
            Assert.Equal(AutomationProfileWriteStatus.Succeeded, deleted.Status);
            Assert.Equal(original.Id, deleted.Catalog.SelectedProfileId);
            var remaining = Assert.Single(deleted.Catalog.Profiles);
            var protectedResult = await repository.DeleteProfileAsync(
                remaining.Id, remaining.Revision, TestContext.Current.CancellationToken);
            Assert.Equal(AutomationProfileWriteStatus.LastProfileProtected, protectedResult.Status);
        });
    }

    [Fact]
    public async Task LegacyBindingMigratesIntoDefaultLayerWithoutChangingIdentity()
    {
        var dataRoot = CreateDataRoot();
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var resolver = new DataPathResolver();
            var bindingId = Guid.NewGuid();
            await using (var connection = new SqliteConnection($"Data Source={resolver.GetDatabasePath()}"))
            {
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE "__EFMigrationsHistory" (
                        "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                        "ProductVersion" TEXT NOT NULL);
                    CREATE TABLE "AppSettings" (
                        "Key" TEXT NOT NULL CONSTRAINT "PK_AppSettings" PRIMARY KEY,
                        "Value" TEXT NOT NULL,
                        "UpdatedAtUtc" TEXT NOT NULL);
                    CREATE TABLE "Bindings" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_Bindings" PRIMARY KEY,
                        "Name" TEXT NOT NULL,
                        "DeviceId" TEXT NOT NULL,
                        "ScanCode" INTEGER NOT NULL,
                        "VirtualKey" INTEGER NOT NULL,
                        "IsExtended" INTEGER NOT NULL,
                        "Modifiers" INTEGER NOT NULL,
                        "TriggerKind" TEXT NOT NULL,
                        "ExecutablePath" TEXT NOT NULL,
                        "IsEnabled" INTEGER NOT NULL,
                        "AllowRepeat" INTEGER NOT NULL,
                        "Version" INTEGER NOT NULL,
                        "CreatedAtUtc" TEXT NOT NULL,
                        "UpdatedAtUtc" TEXT NOT NULL);
                    CREATE INDEX "IX_Bindings_DeviceId_ScanCode_IsExtended"
                        ON "Bindings" ("DeviceId", "ScanCode", "IsExtended");
                    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                        VALUES ('202607170001_InitialPhase1', '10.0.10');
                    INSERT INTO "Bindings"
                        ("Id", "Name", "DeviceId", "ScanCode", "VirtualKey", "IsExtended", "Modifiers",
                         "TriggerKind", "ExecutablePath", "IsEnabled", "AllowRepeat", "Version",
                         "CreatedAtUtc", "UpdatedAtUtc")
                    VALUES
                        ($id, 'Open Notepad', 'kbd_legacy_profile', 79, 97, 0, 0,
                         'Down', 'notepad.exe', 1, 0, 1, $now, $now);
                    """;
                command.Parameters.AddWithValue("$id", bindingId.ToString("D"));
                command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
                _ = await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }

            var factory = new KeyDeckDbContextFactory(resolver);
            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);
            var restored = Assert.Single(await new BindingRepository(factory).GetForDeviceAsync(
                "kbd_legacy_profile", 10, TestContext.Current.CancellationToken));
            var catalog = await new AutomationProfileRepository(factory).GetAllAsync(TestContext.Current.CancellationToken);

            Assert.Equal(Assert.Single(catalog.Profiles).DefaultLayerId, Assert.Single(catalog.Profiles).ActiveLayerId);
            Assert.Equal(bindingId, restored.Id);
            Assert.IsType<LaunchApplicationAction>(restored.Action);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    private static KeyBinding Binding(ushort scanCode) => new(
        Guid.NewGuid(),
        "kbd_profile_test",
        new KeyTrigger(scanCode, 0x61, false, KeyTransition.Down, KeyModifiers.None),
        LaunchApplicationAction.CreateNotepad());

    private static async Task WithDatabaseAsync(Func<KeyDeckDbContextFactory, Task> assertion)
    {
        var dataRoot = CreateDataRoot();
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);
            await assertion(factory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    private static string CreateDataRoot()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
