using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class SqliteBindingPersistenceTests
{
    private const string UnsupportedVersion = "unsupported-version";
    private const string WrongTriggerKind = "wrong-trigger-kind";
    private const string NegativeScanCode = "negative-scan-code";
    private const string OversizedVirtualKey = "oversized-virtual-key";
    private const string UnknownModifier = "unknown-modifier";
    private const string UnapprovedExecutable = "unapproved-executable";
    private const string WrongPhysicalKey = "wrong-physical-key";
    private const string RepeatEnabled = "repeat-enabled";

    [Fact]
    public async Task BindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var resolver = new DataPathResolver();
            var firstFactory = new KeyDeckDbContextFactory(resolver);
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_test_device",
                new KeyTrigger(
                    0x4F,
                    0x61,
                    IsExtended: false,
                    KeyTransition.Down,
                    KeyModifiers.NumLock),
                LaunchApplicationAction.CreateNotepad());
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restartedFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            var restored = await new BindingRepository(restartedFactory).GetForDeviceAsync(
                expected.DeviceId,
                10,
                CancellationToken.None);

            var actual = Assert.Single(restored);
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.DeviceId, actual.DeviceId);
            Assert.Equal(expected.Trigger, actual.Trigger);
            Assert.Equal("notepad.exe", actual.Action.ExecutablePath);
            Assert.False(actual.AllowRepeat);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task SelectedDeviceSurvivesFreshStoreAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            const string expectedDeviceId = "kbd_persisted_selection";
            await new AppSettingsStore(firstFactory).SetSelectedDeviceIdAsync(
                expectedDeviceId,
                CancellationToken.None);

            var restartedFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            var actualDeviceId = await new AppSettingsStore(restartedFactory).GetSelectedDeviceIdAsync(
                CancellationToken.None);

            Assert.Equal(expectedDeviceId, actualDeviceId);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public void RelativeDataRootOverrideIsRejectedBeforeUse()
    {
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(
            DataPathResolver.DataRootEnvironmentVariable,
            @".artifacts\relative-data-root-must-not-be-used");

        try
        {
            var exception = Assert.Throws<InvalidOperationException>(() => new DataPathResolver());
            Assert.Contains("absolute path", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
        }
    }

    [Theory]
    [InlineData(UnsupportedVersion)]
    [InlineData(WrongTriggerKind)]
    [InlineData(NegativeScanCode)]
    [InlineData(OversizedVirtualKey)]
    [InlineData(UnknownModifier)]
    [InlineData(UnapprovedExecutable)]
    [InlineData(WrongPhysicalKey)]
    [InlineData(RepeatEnabled)]
    public async Task CorruptBindingRowIsRejected(string corruption)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(CancellationToken.None);
            var binding = new KeyBinding(
                Guid.NewGuid(),
                "kbd_corruption_test",
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.NumLock),
                LaunchApplicationAction.CreateNotepad());
            await new BindingRepository(factory).UpsertAsync(binding, CancellationToken.None);

            await CorruptBindingAsync(factory, binding.Id, corruption);

            var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
                new BindingRepository(factory).GetForDeviceAsync(
                    binding.DeviceId,
                    10,
                    CancellationToken.None));
            Assert.Contains("persisted binding", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    private static async Task CorruptBindingAsync(
        KeyDeckDbContextFactory factory,
        Guid bindingId,
        string corruption)
    {
        await using var context = factory.CreateDbContext();
        _ = corruption switch
        {
            UnsupportedVersion =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET Version = {2} WHERE Id = {bindingId}"),
            WrongTriggerKind =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET TriggerKind = {"KeyDown"} WHERE Id = {bindingId}"),
            NegativeScanCode =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET ScanCode = {-1} WHERE Id = {bindingId}"),
            OversizedVirtualKey =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET VirtualKey = {65_536} WHERE Id = {bindingId}"),
            UnknownModifier =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET Modifiers = {1 << 10} WHERE Id = {bindingId}"),
            UnapprovedExecutable =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET ExecutablePath = {"calc.exe"} WHERE Id = {bindingId}"),
            WrongPhysicalKey =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET ScanCode = {2}, VirtualKey = {49} WHERE Id = {bindingId}"),
            RepeatEnabled =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET AllowRepeat = {true} WHERE Id = {bindingId}"),
            _ => throw new ArgumentOutOfRangeException(nameof(corruption), corruption, null),
        };
    }

}
