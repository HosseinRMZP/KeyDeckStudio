using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;
using KeyDeckStudio.Windows.Input;
using System.Threading.Channels;

namespace KeyDeckStudio.Agent.Tests.Runtime;

public sealed class GlobalKeyOverrideCoordinatorTests
{
    [Fact]
    public async Task StartsDisabledAndBlocksOnlyEnabledBindingKeysAfterOptIn()
    {
        var hook = new RecordingHook(isAvailable: true);
        var runtimeState = new InMemoryRuntimeStateStore();
        var coordinator = new GlobalKeyOverrideCoordinator(hook, runtimeState);
        await coordinator.StartAsync(TestContext.Current.CancellationToken);
        coordinator.Synchronize(
        [
            Binding(0x4f, isExtended: false, isEnabled: true),
            Binding(0x50, isExtended: true, isEnabled: false),
        ]);

        Assert.False(coordinator.IsEnabled);
        Assert.True(coordinator.SetEnabled(true));
        Assert.True(coordinator.IsEnabled);
        Assert.True(hook.Enabled);
        Assert.Equal([new GlobalKeyOverrideKey(0x4f, false)], hook.Keys);

        using var actionQueue = new AgentActionQueue(runtimeState);
        Assert.True(coordinator.TrySchedule(
            new GlobalKeyOverrideEvent(0x4f, 0x61, false, IsKeyUp: false, IsRepeat: false),
            actionQueue));
        var scheduled = await actionQueue.Reader.ReadAsync(TestContext.Current.CancellationToken);
        Assert.IsType<LaunchApplicationAction>(scheduled.Action);

        Assert.False(coordinator.TrySchedule(
            new GlobalKeyOverrideEvent(0x4f, 0x61, false, IsKeyUp: false, IsRepeat: true),
            actionQueue));

        runtimeState.SetMode(GlobalOperatingMode.Disabled);
        Assert.False(coordinator.IsEnabled);
        Assert.False(hook.Enabled);

        await coordinator.StopAsync(TestContext.Current.CancellationToken);
        Assert.False(hook.Enabled);
        Assert.True(hook.IsDisposed);
    }

    [Fact]
    public void UnavailableHookRejectsEnableAndRemainsFailOpen()
    {
        var hook = new RecordingHook(isAvailable: false);
        var coordinator = new GlobalKeyOverrideCoordinator(hook, new InMemoryRuntimeStateStore());

        Assert.False(coordinator.SetEnabled(true));
        Assert.False(coordinator.IsEnabled);
        Assert.False(hook.Enabled);
    }

    private static KeyBinding Binding(ushort scanCode, bool isExtended, bool isEnabled) => new(
        Guid.NewGuid(),
        "keyboard",
        new KeyTrigger(scanCode, 0x61, isExtended, KeyTransition.Down, KeyModifiers.None),
        LaunchApplicationAction.CreateNotepad(),
        isEnabled);

    private sealed class RecordingHook(bool isAvailable) : IGlobalKeyOverrideHook
    {
        private readonly Channel<GlobalKeyOverrideEvent> events = Channel.CreateUnbounded<GlobalKeyOverrideEvent>();

        public bool IsAvailable { get; } = isAvailable;

        public ChannelReader<GlobalKeyOverrideEvent> Events => events.Reader;

        public long DroppedEventCount => 0;

        internal bool Enabled { get; private set; }

        internal IReadOnlyList<GlobalKeyOverrideKey> Keys { get; private set; } = [];

        internal bool IsDisposed { get; private set; }

        public void Start()
        {
        }

        public void Configure(bool enabled, IEnumerable<GlobalKeyOverrideKey> keys)
        {
            Enabled = enabled;
            Keys = keys.ToArray();
        }

        public void Dispose() => IsDisposed = true;
    }
}
