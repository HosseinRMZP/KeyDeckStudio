using KeyDeckStudio.Agent.Ipc;
using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;
using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Logging.Abstractions;

namespace KeyDeckStudio.Agent.Tests.Ipc;

public sealed class AgentRequestHandlerTests
{
    private const string DeviceId = "keyboard-selected";
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SaveBindingRejectsCapturedNonNumpadKey()
    {
        await using var fixture = new HandlerFixture();
        var captured = Capture(fixture.RuntimeState, CreateMainRowOne());
        var request = CreateSaveRequest(captured);

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.IsSuccess);
        Assert.Equal("NOT_NUMPAD_ONE", response.ErrorCode);
        Assert.Empty(fixture.BindingRepository.Bindings);
    }

    [Fact]
    public async Task SaveBindingPersistsValidNumpadOneCapture()
    {
        await using var fixture = new HandlerFixture();
        var captured = Capture(fixture.RuntimeState, CreateNumpadOne());
        var request = CreateSaveRequest(captured);

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings);
        Assert.Equal(request.Binding!.Id, persisted.Id);
        Assert.Equal(DeviceId, persisted.DeviceId);
        Assert.Equal((ushort)0x4f, persisted.Trigger.ScanCode);
        Assert.Equal((ushort)0x61, persisted.Trigger.VirtualKey);
        Assert.False(persisted.Trigger.IsExtended);
        Assert.Equal(KeyTransition.Down, persisted.Trigger.Transition);
        Assert.Equal(KeyModifiers.NumLock, persisted.Trigger.Modifiers);
        Assert.Equal("notepad.exe", persisted.Action.ExecutablePath);
        Assert.Empty(persisted.Action.Arguments);
        Assert.False(persisted.AllowRepeat);
        Assert.Single(response.Snapshot!.Bindings);
    }

    [Fact]
    public async Task SetModeUpdatesRuntimeStateAndResponseSnapshot()
    {
        await using var fixture = new HandlerFixture();
        var request = CreateRequest(AgentRequestKind.SetMode) with
        {
            Mode = GlobalOperatingModeDto.Disabled,
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.Equal(GlobalOperatingMode.Disabled, fixture.RuntimeState.GetSnapshot().Mode);
        Assert.Equal(GlobalOperatingModeDto.Disabled, response.Snapshot!.Mode);
    }

    [Fact]
    public async Task DeleteBindingDelegatesToRepository()
    {
        await using var fixture = new HandlerFixture();
        var binding = CreateDomainBinding(Guid.NewGuid());
        fixture.BindingRepository.Bindings.Add(binding);
        var request = CreateRequest(AgentRequestKind.DeleteBinding) with
        {
            BindingId = binding.Id,
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.Equal(binding.Id, fixture.BindingRepository.LastDeletedBindingId);
        Assert.Empty(fixture.BindingRepository.Bindings);
    }

    [Fact]
    public async Task SelectDeviceRejectsIdentifierNotReportedByInputSource()
    {
        await using var fixture = new HandlerFixture();
        var request = CreateRequest(AgentRequestKind.SelectDevice) with
        {
            DeviceId = "keyboard-not-connected",
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.IsSuccess);
        Assert.Equal("DEVICE_NOT_FOUND", response.ErrorCode);
        Assert.Null(fixture.RuntimeState.GetSnapshot().SelectedDeviceId);
        Assert.Null(fixture.AppSettingsStore.SelectedDeviceId);
        Assert.Equal(0, fixture.AppSettingsStore.SetCallCount);
    }

    private static NormalizedKeyEvent Capture(
        InMemoryRuntimeStateStore runtimeState,
        NormalizedKeyEvent keyEvent)
    {
        runtimeState.SelectDevice(DeviceId);
        Assert.True(runtimeState.BeginCapture());
        Assert.True(runtimeState.TryCompleteCapture(keyEvent));
        return keyEvent;
    }

    private static NormalizedKeyEvent CreateMainRowOne() => new(
        DeviceId,
        ScanCode: 0x02,
        VirtualKey: 0x31,
        IsExtended: false,
        KeyTransition.Down,
        KeyModifiers.None,
        IsRepeat: false,
        Timestamp);

    private static NormalizedKeyEvent CreateNumpadOne() => new(
        DeviceId,
        ScanCode: 0x4f,
        VirtualKey: 0x61,
        IsExtended: false,
        KeyTransition.Down,
        KeyModifiers.NumLock,
        IsRepeat: false,
        Timestamp);

    private static AgentRequest CreateSaveRequest(NormalizedKeyEvent captured) =>
        CreateRequest(AgentRequestKind.SaveNotepadBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                captured.DeviceId,
                new KeyTriggerDto(
                    captured.ScanCode,
                    captured.VirtualKey,
                    captured.IsExtended,
                    (KeyTransitionDto)captured.Transition,
                    (KeyModifiersDto)captured.Modifiers),
                BindingActionKindDto.Notepad,
                IsEnabled: true,
                AllowRepeat: false),
        };

    private static AgentRequest CreateRequest(AgentRequestKind kind) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        kind);

    private static KeyBinding CreateDomainBinding(Guid id) => new(
        id,
        DeviceId,
        new KeyTrigger(0x4f, 0x61, false, KeyTransition.Down, KeyModifiers.NumLock),
        LaunchApplicationAction.CreateNotepad());

    private sealed class HandlerFixture : IAsyncDisposable
    {
        private readonly AgentInputQueue inputQueue = new();
        private readonly AgentDiagnosticsState diagnostics = new();

        internal HandlerFixture()
        {
            InputSource = new RawInputKeyboardSource(inputQueue.Channel.Writer);
            var snapshotFactory = new AgentSnapshotFactory(
                RuntimeState,
                BindingRepository,
                InputSource,
                inputQueue,
                diagnostics);
            Handler = new AgentRequestHandler(
                RuntimeState,
                BindingRepository,
                AppSettingsStore,
                InputSource,
                snapshotFactory,
                diagnostics,
                NullLogger<AgentRequestHandler>.Instance);
        }

        internal InMemoryRuntimeStateStore RuntimeState { get; } = new();

        internal FakeBindingRepository BindingRepository { get; } = new();

        internal FakeAppSettingsStore AppSettingsStore { get; } = new();

        internal RawInputKeyboardSource InputSource { get; }

        internal AgentRequestHandler Handler { get; }

        public ValueTask DisposeAsync() => InputSource.DisposeAsync();
    }

    private sealed class FakeBindingRepository : IBindingRepository
    {
        internal List<KeyBinding> Bindings { get; } = [];

        internal Guid? LastDeletedBindingId { get; private set; }

        public Task<IReadOnlyList<KeyBinding>> GetForDeviceAsync(
            string deviceId,
            int maximumCount,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<KeyBinding> result = Bindings
                .Where(binding => string.Equals(binding.DeviceId, deviceId, StringComparison.Ordinal))
                .Take(maximumCount)
                .ToArray();
            return Task.FromResult(result);
        }

        public Task UpsertAsync(KeyBinding binding, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Bindings.RemoveAll(candidate => candidate.Id == binding.Id);
            Bindings.Add(binding);
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(Guid bindingId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastDeletedBindingId = bindingId;
            return Task.FromResult(Bindings.RemoveAll(binding => binding.Id == bindingId) > 0);
        }
    }

    private sealed class FakeAppSettingsStore : IAppSettingsStore
    {
        internal string? SelectedDeviceId { get; private set; }

        internal int SetCallCount { get; private set; }

        public Task<string?> GetSelectedDeviceIdAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(SelectedDeviceId);
        }

        public Task SetSelectedDeviceIdAsync(string deviceId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SelectedDeviceId = deviceId;
            SetCallCount++;
            return Task.CompletedTask;
        }
    }
}
