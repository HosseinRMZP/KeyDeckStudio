using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.Input;
using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Application.Tests;

public sealed class KeyEventProcessorTests
{
    private const string SelectedDeviceId = "keyboard-selected";
    private const string OtherDeviceId = "keyboard-other";
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactSelectedDeviceAndKeySchedulesNotepad()
    {
        var binding = CreateBinding(SelectedDeviceId);
        var fixture = CreateFixture(binding);

        var result = await fixture.Processor.ProcessAsync(CreateNumpadOne(SelectedDeviceId), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.ActionScheduled, result.Outcome);
        Assert.Equal(binding.Id, result.BindingId);
        Assert.Null(result.ActionResult);
        Assert.Equal(1, fixture.Scheduler.ScheduleCount);
        Assert.Equal(
            "notepad.exe",
            Assert.IsType<LaunchApplicationAction>(fixture.Scheduler.LastAction).ExecutablePath);
    }

    [Fact]
    public async Task RepeatEventDoesNotLaunchDefaultBinding()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));

        var result = await fixture.Processor.ProcessAsync(
            CreateNumpadOne(SelectedDeviceId, isRepeat: true),
            TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.IgnoredRepeat, result.Outcome);
        Assert.Equal(0, fixture.Scheduler.ScheduleCount);
    }

    [Fact]
    public async Task EventFromOtherDeviceDoesNotLaunch()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));

        var result = await fixture.Processor.ProcessAsync(CreateNumpadOne(OtherDeviceId), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.IgnoredByDeviceSelection, result.Outcome);
        Assert.Equal(0, fixture.Scheduler.ScheduleCount);
        Assert.Equal(0, fixture.Repository.QueryCount);
    }

    [Fact]
    public async Task RepositoryResultForWrongDeviceDoesNotLaunch()
    {
        var fixture = CreateFixture(CreateBinding(OtherDeviceId));

        var result = await fixture.Processor.ProcessAsync(CreateNumpadOne(SelectedDeviceId), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.NoBinding, result.Outcome);
        Assert.Equal(0, fixture.Scheduler.ScheduleCount);
    }

    [Theory]
    [InlineData(GlobalOperatingMode.Paused)]
    [InlineData(GlobalOperatingMode.Disabled)]
    public async Task NonEnabledModePreventsLaunch(GlobalOperatingMode mode)
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));
        fixture.State.SetMode(mode);

        var result = await fixture.Processor.ProcessAsync(CreateNumpadOne(SelectedDeviceId), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.IgnoredByMode, result.Outcome);
        Assert.Equal(0, fixture.Scheduler.ScheduleCount);
    }

    [Fact]
    public async Task EmergencyShortcutTogglesWhileDisabled()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));
        fixture.State.SetMode(GlobalOperatingMode.Disabled);

        var result = await fixture.Processor.ProcessAsync(CreateEmergencyEvent(), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.EmergencyModeChanged, result.Outcome);
        Assert.Equal(GlobalOperatingMode.Enabled, result.OperatingMode);
        Assert.Equal(GlobalOperatingMode.Enabled, fixture.State.GetSnapshot().Mode);
        Assert.Equal(0, fixture.Scheduler.ScheduleCount);
    }

    [Fact]
    public async Task EmergencyShortcutChangesPausedToDisabled()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));
        fixture.State.SetMode(GlobalOperatingMode.Paused);

        var result = await fixture.Processor.ProcessAsync(CreateEmergencyEvent(), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.EmergencyModeChanged, result.Outcome);
        Assert.Equal(GlobalOperatingMode.Disabled, result.OperatingMode);
        Assert.Equal(GlobalOperatingMode.Disabled, fixture.State.GetSnapshot().Mode);
    }

    [Fact]
    public async Task RepeatedEmergencyShortcutDoesNotToggleAgain()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));
        fixture.State.SetMode(GlobalOperatingMode.Disabled);

        var result = await fixture.Processor.ProcessAsync(
            CreateEmergencyEvent(isRepeat: true),
            TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.IgnoredByMode, result.Outcome);
        Assert.Equal(GlobalOperatingMode.Disabled, fixture.State.GetSnapshot().Mode);
    }

    [Fact]
    public async Task CaptureAcceptsOnlySelectedDevice()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));
        Assert.True(fixture.State.BeginCapture());

        var otherResult = await fixture.Processor.ProcessAsync(CreateNumpadOne(OtherDeviceId), TestContext.Current.CancellationToken);
        var capturedResult = await fixture.Processor.ProcessAsync(CreateNumpadOne(SelectedDeviceId), TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.IgnoredByDeviceSelection, otherResult.Outcome);
        Assert.Equal(KeyEventProcessingOutcome.Captured, capturedResult.Outcome);
        Assert.Equal(SelectedDeviceId, fixture.State.GetSnapshot().CapturedKey?.DeviceId);
        Assert.Equal(0, fixture.Scheduler.ScheduleCount);
    }

    [Fact]
    public async Task FullActionQueueReturnsBoundedFailure()
    {
        var fixture = CreateFixture(CreateBinding(SelectedDeviceId));
        fixture.Scheduler.Accept = false;

        var result = await fixture.Processor.ProcessAsync(
            CreateNumpadOne(SelectedDeviceId),
            TestContext.Current.CancellationToken);

        Assert.Equal(KeyEventProcessingOutcome.ActionQueueFull, result.Outcome);
        Assert.Equal("action_queue_full", result.ActionResult?.ErrorCode);
        Assert.Equal("action_queue_full", fixture.State.GetSnapshot().LastActionResult?.ErrorCode);
    }

    private static TestFixture CreateFixture(params KeyBinding[] bindings)
    {
        var repository = new FakeBindingRepository(bindings);
        var scheduler = new FakeActionScheduler();
        var state = new InMemoryRuntimeStateStore();
        state.SelectDevice(SelectedDeviceId);

        return new TestFixture(
            new KeyEventProcessor(repository, scheduler, state, new EmergencyShortcutDetector()),
            repository,
            scheduler,
            state);
    }

    private static KeyBinding CreateBinding(string deviceId, bool allowRepeat = false) =>
        new(
            Guid.NewGuid(),
            deviceId,
            new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.NumLock),
            LaunchApplicationAction.CreateNotepad(),
            allowRepeat: allowRepeat);

    private static NormalizedKeyEvent CreateNumpadOne(string deviceId, bool isRepeat = false) =>
        new(
            deviceId,
            ScanCode: 0x4F,
            VirtualKey: 0x61,
            IsExtended: false,
            KeyTransition.Down,
            KeyModifiers.NumLock,
            isRepeat,
            Timestamp);

    private static NormalizedKeyEvent CreateEmergencyEvent(bool isRepeat = false) =>
        new(
            OtherDeviceId,
            ScanCode: 0x58,
            VirtualKey: EmergencyShortcutDetector.F12VirtualKey,
            IsExtended: false,
            KeyTransition.Down,
            KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.NumLock,
            isRepeat,
            Timestamp);

    private sealed record TestFixture(
        KeyEventProcessor Processor,
        FakeBindingRepository Repository,
        FakeActionScheduler Scheduler,
        InMemoryRuntimeStateStore State);

    private sealed class FakeBindingRepository(IEnumerable<KeyBinding> bindings) : IBindingRepository
    {
        private readonly List<KeyBinding> _bindings = [.. bindings];

        public int QueryCount { get; private set; }

        public Task<IReadOnlyList<KeyBinding>> GetForDeviceAsync(
            string deviceId,
            int maximumCount,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            QueryCount++;
            return Task.FromResult<IReadOnlyList<KeyBinding>>(_bindings.Take(maximumCount).ToArray());
        }

        public Task UpsertAsync(KeyBinding binding, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _bindings.RemoveAll(existing => existing.Id == binding.Id);
            _bindings.Add(binding);
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(Guid bindingId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_bindings.RemoveAll(binding => binding.Id == bindingId) > 0);
        }
    }

    private sealed class FakeActionScheduler : IActionScheduler
    {
        public bool Accept { get; set; } = true;

        public int ScheduleCount { get; private set; }

        public BindingAction? LastAction { get; private set; }

        public bool TrySchedule(Guid bindingId, BindingAction action)
        {
            if (!Accept)
            {
                return false;
            }

            ScheduleCount++;
            LastAction = action;
            return true;
        }
    }
}
