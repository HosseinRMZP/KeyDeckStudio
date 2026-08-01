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
    private const string ZeroPhysicalKey = "zero-physical-key";
    private const string RepeatEnabled = "repeat-enabled";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ControlledMediaBindingSurvivesRestartWithoutResolvedPath(bool audio)
    {
        var dataRoot = Path.Combine(
            AppContext.BaseDirectory,
            "test-data",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(CancellationToken.None);
            const string audioReference = "aud_11111111111111111111111111111111";
            const string videoReference = "vid_22222222222222222222222222222222";
            var expected = new KeyBinding(
                Guid.NewGuid(),
                audio ? "kbd_controlled_audio" : "kbd_controlled_video",
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
                audio
                    ? (BindingAction)new PlayControlledAudioAction(audioReference)
                    : new PlayVideoAction(videoReference));

            await new BindingRepository(factory).UpsertAsync(expected, CancellationToken.None);
            var restored = Assert.Single(await new BindingRepository(
                    new KeyDeckDbContextFactory(new DataPathResolver()))
                .GetForDeviceAsync(expected.DeviceId, 10, CancellationToken.None));

            var reference = restored.Action switch
            {
                PlayControlledAudioAction action => action.MediaReferenceId,
                PlayVideoAction action => action.MediaReferenceId,
                _ => throw new Xunit.Sdk.XunitException("Unexpected controlled-media action."),
            };
            Assert.Equal(audio ? audioReference : videoReference, reference);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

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
            Assert.Equal("notepad.exe", Assert.IsType<LaunchApplicationAction>(actual.Action).ExecutablePath);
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
    public async Task ApprovedApplicationBindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var executablePath = Path.Combine(dataRoot, "ApprovedApp.exe");
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_application_device",
                new KeyTrigger(0x50, 0x62, false, KeyTransition.Down, KeyModifiers.None),
                new LaunchApplicationAction(executablePath));
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restartedFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            var restored = await new BindingRepository(restartedFactory).GetForDeviceAsync(
                expected.DeviceId,
                10,
                CancellationToken.None);

            var actual = Assert.Single(restored);
            var actualAction = Assert.IsType<LaunchApplicationAction>(actual.Action);
            Assert.Equal(executablePath, actualAction.ExecutablePath);
            Assert.Empty(actualAction.Arguments);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovedAudioBindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var audioPath = Path.Combine(dataRoot, "voice.wav");
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_audio_device",
                new KeyTrigger(0x51, 0x63, false, KeyTransition.Down, KeyModifiers.None),
                new PlayAudioAction(audioPath));
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restartedFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            var restored = await new BindingRepository(restartedFactory).GetForDeviceAsync(
                expected.DeviceId,
                10,
                CancellationToken.None);

            Assert.Equal(audioPath, Assert.IsType<PlayAudioAction>(Assert.Single(restored).Action).FilePath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovedTextBindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            const string text = "سلام، این متن با کیبورد اضافی نوشته شد.";
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_text_device",
                new KeyTrigger(0x4B, 0x64, false, KeyTransition.Down, KeyModifiers.None),
                new InsertTextAction(text));
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restartedFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            var restored = await new BindingRepository(restartedFactory).GetForDeviceAsync(
                expected.DeviceId,
                10,
                CancellationToken.None);

            var actual = Assert.Single(restored);
            var actualAction = Assert.IsType<InsertTextAction>(actual.Action);
            Assert.Equal(text, actualAction.Text);
            Assert.True(actualAction.EraseTriggerCharacter);
            Assert.Equal(KeyTransition.Up, actual.Trigger.Transition);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task TargetBoundNotepadTextBindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            const string text = "target-bound Notepad text";
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_notepad_text_device",
                new KeyTrigger(0x4B, 0x64, false, KeyTransition.Down, KeyModifiers.None),
                new WriteNotepadTextAction(text));
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restored = await new BindingRepository(
                    new KeyDeckDbContextFactory(new DataPathResolver()))
                .GetForDeviceAsync(expected.DeviceId, 10, CancellationToken.None);

            var actual = Assert.Single(restored);
            Assert.Equal(KeyTransition.Down, actual.Trigger.Transition);
            Assert.Equal(text, Assert.IsType<WriteNotepadTextAction>(actual.Action).Text);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ApprovedWebsiteBindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_website_device",
                new KeyTrigger(0x4D, 0x66, false, KeyTransition.Down, KeyModifiers.None),
                new OpenWebsiteAction("https://example.com/path"));
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restored = await new BindingRepository(new KeyDeckDbContextFactory(new DataPathResolver()))
                .GetForDeviceAsync(expected.DeviceId, 10, CancellationToken.None);

            Assert.Equal(
                "https://example.com/path",
                Assert.IsType<OpenWebsiteAction>(Assert.Single(restored).Action).Url);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task SequenceBindingSurvivesFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            const string text = "sequence text";
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var expected = new KeyBinding(
                Guid.NewGuid(),
                "kbd_sequence_device",
                new KeyTrigger(0x4C, 0x65, false, KeyTransition.Up, KeyModifiers.NumLock),
                new SequenceAction(
                    [
                        new InsertTextAction(text, eraseTriggerCharacter: true),
                        new DelayAction(500),
                        LaunchApplicationAction.CreateNotepad(),
                    ]));
            await new BindingRepository(firstFactory).UpsertAsync(expected, CancellationToken.None);

            var restored = await new BindingRepository(
                    new KeyDeckDbContextFactory(new DataPathResolver()))
                .GetForDeviceAsync(expected.DeviceId, 10, CancellationToken.None);

            var actual = Assert.Single(restored);
            var sequence = Assert.IsType<SequenceAction>(actual.Action);
            Assert.Equal(KeyTransition.Up, actual.Trigger.Transition);
            Assert.Equal(text, Assert.IsType<InsertTextAction>(sequence.Actions[0]).Text);
            Assert.Equal(500, Assert.IsType<DelayAction>(sequence.Actions[1]).Milliseconds);
            Assert.IsType<LaunchApplicationAction>(sequence.Actions[2]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task SavingAChangedTransitionReplacesTheExistingPhysicalKeyBinding()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(CancellationToken.None);
            var repository = new BindingRepository(factory);
            const string deviceId = "kbd_single_binding_per_key";
            var first = new KeyBinding(
                Guid.NewGuid(),
                deviceId,
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
                LaunchApplicationAction.CreateNotepad());
            var replacement = new KeyBinding(
                Guid.NewGuid(),
                deviceId,
                new KeyTrigger(0x4F, 0x23, false, KeyTransition.Up, KeyModifiers.NumLock),
                new InsertTextAction("replacement"));

            await repository.UpsertAsync(first, CancellationToken.None);
            await repository.UpsertAsync(replacement, CancellationToken.None);

            var actual = Assert.Single(await repository.GetForDeviceAsync(deviceId, 10, CancellationToken.None));
            Assert.Equal(replacement.Id, actual.Id);
            Assert.Equal(KeyTransition.Up, actual.Trigger.Transition);
            Assert.IsType<InsertTextAction>(actual.Action);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task UniqueLayerKeyRejectsDuplicatesAndDeleteRemovesTheBinding()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(CancellationToken.None);
            var repository = new BindingRepository(factory);
            var current = new KeyBinding(
                Guid.NewGuid(),
                "kbd_legacy_duplicate",
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
                LaunchApplicationAction.CreateNotepad());
            await repository.UpsertAsync(current, CancellationToken.None);

            var legacyId = Guid.NewGuid();
            await using (var context = factory.CreateDbContext())
            {
                _ = await Assert.ThrowsAsync<SqliteException>(() =>
                    context.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO Bindings
                            (Id, Name, DeviceId, ScanCode, VirtualKey, IsExtended, Modifiers, TriggerKind,
                             ExecutablePath, IsEnabled, AllowRepeat, Version, CreatedAtUtc, UpdatedAtUtc)
                        SELECT {legacyId}, Name, DeviceId, ScanCode, VirtualKey, IsExtended, Modifiers, {"Up"},
                               ExecutablePath, IsEnabled, AllowRepeat, Version, CreatedAtUtc, UpdatedAtUtc
                        FROM Bindings
                        WHERE Id = {current.Id}
                        """, TestContext.Current.CancellationToken));
            }

            Assert.Single(await repository.GetForDeviceAsync(current.DeviceId, 10, CancellationToken.None));
            Assert.True(await repository.DeleteAsync(current.Id, CancellationToken.None));
            Assert.Empty(await repository.GetForDeviceAsync(current.DeviceId, 10, CancellationToken.None));
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task DeviceNicknameAndLayoutSurviveFreshRepositoryAndContext()
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);

        try
        {
            const string deviceId = "kbd_visual_settings";
            var firstFactory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(firstFactory).InitializeAsync(CancellationToken.None);
            var firstStore = new DeviceSettingsStore(firstFactory);
            await firstStore.SetNicknameAsync(deviceId, "Editing Numpad", CancellationToken.None);
            await firstStore.SetLayoutAsync(deviceId, "full-size-ansi-104", CancellationToken.None);

            var restartedStore = new DeviceSettingsStore(
                new KeyDeckDbContextFactory(new DataPathResolver()));
            var restored = (await restartedStore.GetForDevicesAsync([deviceId], CancellationToken.None))[deviceId];

            Assert.Equal("Editing Numpad", restored.Nickname);
            Assert.Equal("full-size-ansi-104", restored.LayoutId);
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
    [InlineData(ZeroPhysicalKey)]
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
            ZeroPhysicalKey =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET ScanCode = {0}, VirtualKey = {49} WHERE Id = {bindingId}"),
            RepeatEnabled =>
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Bindings SET AllowRepeat = {true} WHERE Id = {bindingId}"),
            _ => throw new ArgumentOutOfRangeException(nameof(corruption), corruption, null),
        };
    }

}
