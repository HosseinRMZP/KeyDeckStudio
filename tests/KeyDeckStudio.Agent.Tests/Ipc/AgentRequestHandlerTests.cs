using KeyDeckStudio.Agent.Automation;
using KeyDeckStudio.Agent.Ipc;
using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Automation;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;
using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Logging.Abstractions;
using System.Threading.Channels;

namespace KeyDeckStudio.Agent.Tests.Ipc;

public sealed class AgentRequestHandlerTests
{
    private const string DeviceId = "keyboard-selected";
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GlobalKeyOverrideCanBeEnabledForTheCurrentAgentSession()
    {
        await using var fixture = new HandlerFixture();
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SetGlobalKeyOverride,
            GlobalKeyOverrideEnabled: true);

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.True(response.Snapshot!.GlobalKeyOverrideAvailable);
        Assert.True(response.Snapshot.GlobalKeyOverrideEnabled);
    }

    [Fact]
    public async Task SaveBindingPersistsSelectedVisualKeyWithoutCapture()
    {
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var captured = CreateMainRowOne();
        var request = CreateSaveRequest(captured);

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings);
        Assert.Equal((ushort)0x02, persisted.Trigger.ScanCode);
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
        var persistedAction = Assert.IsType<LaunchApplicationAction>(persisted.Action);
        Assert.Equal("notepad.exe", persistedAction.ExecutablePath);
        Assert.Empty(persistedAction.Arguments);
        Assert.False(persisted.AllowRepeat);
        Assert.Single(response.Snapshot!.Bindings);
    }

    [Fact]
    public async Task SaveApplicationBindingPersistsExplicitExistingExecutable()
    {
        var executablePath = Path.Combine(AppContext.BaseDirectory, $"approved-{Guid.NewGuid():N}.exe");
        await File.WriteAllBytesAsync(executablePath, [0], TestContext.Current.CancellationToken);
        try
        {
            await using var fixture = new HandlerFixture();
            fixture.RuntimeState.SelectDevice(DeviceId);
            var request = CreateRequest(AgentRequestKind.SaveApplicationBinding) with
            {
                Binding = new BindingDto(
                    Guid.NewGuid(),
                    DeviceId,
                    new KeyTriggerDto(0x50, 0x62, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                    BindingActionKindDto.Application,
                    IsEnabled: true,
                    AllowRepeat: false,
                    ExecutablePath: executablePath),
            };

            var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

            Assert.True(response.IsSuccess, response.ErrorMessage);
            var persisted = Assert.Single(fixture.BindingRepository.Bindings);
            Assert.Equal(executablePath, Assert.IsType<LaunchApplicationAction>(persisted.Action).ExecutablePath);
            var snapshotBinding = Assert.Single(response.Snapshot!.Bindings);
            Assert.Equal(BindingActionKindDto.Application, snapshotBinding.ActionKind);
            Assert.Equal(executablePath, snapshotBinding.ExecutablePath);
        }
        finally
        {
            File.Delete(executablePath);
        }
    }

    [Fact]
    public async Task SaveApplicationBindingRejectsMissingExecutable()
    {
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveApplicationBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(0x50, 0x62, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                BindingActionKindDto.Application,
                IsEnabled: true,
                AllowRepeat: false,
                ExecutablePath: Path.Combine(AppContext.BaseDirectory, "missing.exe")),
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.IsSuccess);
        Assert.Equal("APPLICATION_NOT_FOUND", response.ErrorCode);
        Assert.Empty(fixture.BindingRepository.Bindings);
    }

    [Fact]
    public async Task SaveAudioBindingPersistsExplicitExistingFile()
    {
        var audioPath = Path.Combine(AppContext.BaseDirectory, $"voice-{Guid.NewGuid():N}.wav");
        await File.WriteAllBytesAsync(audioPath, [0], TestContext.Current.CancellationToken);
        try
        {
            await using var fixture = new HandlerFixture();
            fixture.RuntimeState.SelectDevice(DeviceId);
            var request = CreateRequest(AgentRequestKind.SaveAudioBinding) with
            {
                Binding = new BindingDto(
                    Guid.NewGuid(),
                    DeviceId,
                    new KeyTriggerDto(0x51, 0x63, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                    BindingActionKindDto.Audio,
                    IsEnabled: true,
                    AllowRepeat: false,
                    AudioFilePath: audioPath),
            };

            var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

            Assert.True(response.IsSuccess, response.ErrorMessage);
            Assert.Equal(audioPath, Assert.IsType<PlayAudioAction>(Assert.Single(fixture.BindingRepository.Bindings).Action).FilePath);
            Assert.Equal(audioPath, Assert.Single(response.Snapshot!.Bindings).AudioFilePath);
        }
        finally
        {
            File.Delete(audioPath);
        }
    }

    [Theory]
    [InlineData(LocalMediaKindDto.Audio, "aud_11111111111111111111111111111111")]
    [InlineData(LocalMediaKindDto.Video, "vid_22222222222222222222222222222222")]
    public async Task SaveControlledMediaBindingPersistsOpaqueReference(
        LocalMediaKindDto mediaKind,
        string referenceId)
    {
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveControlledMediaBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(
                    0x51,
                    0x63,
                    false,
                    KeyTransitionDto.Down,
                    KeyModifiersDto.None),
                BindingActionKindDto.ControlledMedia,
                IsEnabled: true,
                AllowRepeat: false,
                MediaReferenceId: referenceId,
                MediaKind: mediaKind),
        };

        var response = await fixture.Handler.HandleAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings).Action;
        Assert.Equal(
            referenceId,
            persisted switch
            {
                PlayControlledAudioAction audio => audio.MediaReferenceId,
                PlayVideoAction video => video.MediaReferenceId,
                _ => throw new Xunit.Sdk.XunitException(
                    "Unexpected controlled-media action."),
            });
        var snapshot = Assert.Single(response.Snapshot!.Bindings);
        Assert.Equal(BindingActionKindDto.ControlledMedia, snapshot.ActionKind);
        Assert.Equal(mediaKind, snapshot.MediaKind);
        Assert.Equal(referenceId, snapshot.MediaReferenceId);
        Assert.Null(snapshot.AudioFilePath);
    }

    [Fact]
    public async Task SaveTextBindingPersistsExplicitApprovedText()
    {
        const string text = "سلام، این متن با کیبورد اضافی نوشته شد.";
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveTextBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(0x4B, 0x64, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                BindingActionKindDto.Text,
                IsEnabled: true,
                AllowRepeat: false,
                TextValue: text),
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings);
        var persistedAction = Assert.IsType<InsertTextAction>(persisted.Action);
        Assert.Equal(text, persistedAction.Text);
        Assert.True(persistedAction.EraseTriggerCharacter);
        Assert.Equal(KeyTransition.Up, persisted.Trigger.Transition);
        var snapshotBinding = Assert.Single(response.Snapshot!.Bindings);
        Assert.Equal(BindingActionKindDto.Text, snapshotBinding.ActionKind);
        Assert.Equal(text, snapshotBinding.TextValue);
    }

    [Fact]
    public async Task SaveNotepadTextBindingPersistsTargetBoundActionOnKeyDown()
    {
        const string text = "متن هدف‌بسته";
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveNotepadTextBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(0x4B, 0x64, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                BindingActionKindDto.NotepadText,
                IsEnabled: true,
                AllowRepeat: false,
                TextValue: text),
        };

        var response = await fixture.Handler.HandleAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings);
        Assert.Equal(KeyTransition.Down, persisted.Trigger.Transition);
        Assert.Equal(text, Assert.IsType<WriteNotepadTextAction>(persisted.Action).Text);
        var snapshotBinding = Assert.Single(response.Snapshot!.Bindings);
        Assert.Equal(BindingActionKindDto.NotepadText, snapshotBinding.ActionKind);
        Assert.Equal(text, snapshotBinding.TextValue);
    }

    [Fact]
    public async Task SaveWebsiteBindingPersistsReviewedHttpsUrl()
    {
        const string url = "https://example.com/path";
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveWebsiteBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(0x4D, 0x66, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                BindingActionKindDto.Website,
                IsEnabled: true,
                AllowRepeat: false,
                WebsiteUrl: url),
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.Equal(url, Assert.IsType<OpenWebsiteAction>(Assert.Single(fixture.BindingRepository.Bindings).Action).Url);
        var snapshotBinding = Assert.Single(response.Snapshot!.Bindings);
        Assert.Equal(BindingActionKindDto.Website, snapshotBinding.ActionKind);
        Assert.Equal(url, snapshotBinding.WebsiteUrl);
    }

    [Fact]
    public async Task SaveSequenceBindingPersistsReviewedOrderAndSnapshot()
    {
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveSequenceBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(0x4C, 0x65, false, KeyTransitionDto.Down, KeyModifiersDto.NumLock),
                BindingActionKindDto.Sequence,
                IsEnabled: true,
                AllowRepeat: false,
                SequenceActions:
                [
                    new SequenceActionDto(BindingActionKindDto.Text, TextValue: "sequence text"),
                    new SequenceActionDto(BindingActionKindDto.Delay, DelayMilliseconds: 500),
                    new SequenceActionDto(BindingActionKindDto.Notepad),
                ]),
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings);
        var sequence = Assert.IsType<SequenceAction>(persisted.Action);
        Assert.Equal(KeyTransition.Up, persisted.Trigger.Transition);
        Assert.IsType<InsertTextAction>(sequence.Actions[0]);
        Assert.Equal(500, Assert.IsType<DelayAction>(sequence.Actions[1]).Milliseconds);
        Assert.IsType<LaunchApplicationAction>(sequence.Actions[2]);
        var snapshotBinding = Assert.Single(response.Snapshot!.Bindings);
        Assert.Equal(BindingActionKindDto.Sequence, snapshotBinding.ActionKind);
        Assert.Equal(3, snapshotBinding.SequenceActions!.Count);
        Assert.Equal(500, snapshotBinding.SequenceActions[1].DelayMilliseconds);
    }

    [Fact]
    public async Task SaveReviewedNotepadDelayTextSequencePreservesExactSafeShape()
    {
        const string text = "reviewed final text";
        await using var fixture = new HandlerFixture();
        fixture.RuntimeState.SelectDevice(DeviceId);
        var request = CreateRequest(AgentRequestKind.SaveSequenceBinding) with
        {
            Binding = new BindingDto(
                Guid.NewGuid(),
                DeviceId,
                new KeyTriggerDto(0x4C, 0x65, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                BindingActionKindDto.Sequence,
                IsEnabled: true,
                AllowRepeat: false,
                SequenceActions:
                [
                    new SequenceActionDto(BindingActionKindDto.Notepad),
                    new SequenceActionDto(BindingActionKindDto.Delay, DelayMilliseconds: 750),
                    new SequenceActionDto(BindingActionKindDto.Text, TextValue: text),
                ]),
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        var persisted = Assert.Single(fixture.BindingRepository.Bindings);
        var sequence = Assert.IsType<SequenceAction>(persisted.Action);
        Assert.Equal(KeyTransition.Down, persisted.Trigger.Transition);
        Assert.IsType<LaunchApplicationAction>(sequence.Actions[0]);
        Assert.Equal(750, Assert.IsType<DelayAction>(sequence.Actions[1]).Milliseconds);
        var textAction = Assert.IsType<InsertTextAction>(sequence.Actions[2]);
        Assert.Equal(text, textAction.Text);
        Assert.False(textAction.EraseTriggerCharacter);
        var snapshot = Assert.Single(response.Snapshot!.Bindings).SequenceActions!;
        Assert.Equal(text, snapshot[2].TextValue);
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

    [Fact]
    public async Task SwitchLayerUsesVersionedRepositoryOperationAndReturnsCatalog()
    {
        await using var fixture = new HandlerFixture();
        var initial = await fixture.Handler.HandleAsync(
            CreateRequest(AgentRequestKind.GetSnapshot),
            TestContext.Current.CancellationToken);
        var profile = Assert.Single(initial.Snapshot!.Automation!.Profiles);
        var layer = Assert.Single(profile.Layers);
        var request = CreateRequest(AgentRequestKind.SwitchAutomationLayer) with
        {
            ProfileId = profile.Id,
            LayerId = layer.Id,
            ExpectedRevision = profile.Revision,
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.Equal(1, fixture.AutomationProfileRepository.SwitchLayerCallCount);
        Assert.NotNull(response.Snapshot!.Automation);
    }

    [Fact]
    public async Task LocalAutomationWorkflowFailsClosedWhileFeatureIsDisabled()
    {
        await using var fixture = new HandlerFixture();
        var request = CreateRequest(AgentRequestKind.SubmitLocalAutomationWorkflow) with
        {
            LocalAutomationWorkflow = CreateLocalAutomationWorkflowCommand(),
        };

        var response = await fixture.Handler.HandleAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.IsSuccess);
        Assert.Equal("FEATURE_DISABLED", response.ErrorCode);
        Assert.Empty(fixture.BindingRepository.Bindings);
        Assert.Equal(0, fixture.WorkflowService.CallCount);
    }

    [Theory]
    [InlineData(LocalAutomationWorkflowStatus.Promoted)]
    [InlineData(LocalAutomationWorkflowStatus.ExactReplay)]
    public async Task EnabledLocalAutomationWorkflowMapsClosedSuccess(
        LocalAutomationWorkflowStatus status)
    {
        await using var fixture = new HandlerFixture(
            localWorkflowEnabled: true,
            status);
        var response = await fixture.Handler.HandleAsync(
            CreateRequest(AgentRequestKind.SubmitLocalAutomationWorkflow) with
            {
                LocalAutomationWorkflow = CreateLocalAutomationWorkflowCommand(),
            },
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.NotNull(response.Snapshot);
        Assert.Equal(1, fixture.WorkflowService.CallCount);
    }

    [Theory]
    [InlineData(LocalAutomationWorkflowStatus.SavedAsDraftRequiresRuntimeUpgrade, "AUTOMATION_RUNTIME_UPGRADE_REQUIRED")]
    [InlineData(LocalAutomationWorkflowStatus.ProposalChanged, "AUTOMATION_PROPOSAL_CHANGED")]
    [InlineData(LocalAutomationWorkflowStatus.InvalidProposal, "AUTOMATION_PROPOSAL_INVALID")]
    [InlineData(LocalAutomationWorkflowStatus.MissingInformation, "AUTOMATION_INFORMATION_MISSING")]
    [InlineData(LocalAutomationWorkflowStatus.PlanRevisionConflict, "AUTOMATION_PLAN_REVISION_CONFLICT")]
    [InlineData(LocalAutomationWorkflowStatus.PlanConflict, "AUTOMATION_PLAN_CONFLICT")]
    [InlineData(LocalAutomationWorkflowStatus.AssignmentRejected, "AUTOMATION_ASSIGNMENT_REJECTED")]
    [InlineData(LocalAutomationWorkflowStatus.PromotionRejected, "AUTOMATION_PROMOTION_REJECTED")]
    public async Task EnabledLocalAutomationWorkflowMapsClosedFailure(
        LocalAutomationWorkflowStatus status,
        string expectedCode)
    {
        await using var fixture = new HandlerFixture(localWorkflowEnabled: true, status);
        var response = await fixture.Handler.HandleAsync(
            CreateRequest(AgentRequestKind.SubmitLocalAutomationWorkflow) with
            {
                LocalAutomationWorkflow = CreateLocalAutomationWorkflowCommand(),
            },
            TestContext.Current.CancellationToken);

        Assert.False(response.IsSuccess);
        Assert.Equal(expectedCode, response.ErrorCode);
        Assert.Equal(1, fixture.WorkflowService.CallCount);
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

    private static LocalAutomationWorkflowCommandDto CreateLocalAutomationWorkflowCommand()
    {
        var proposalId = Guid.NewGuid();
        return new LocalAutomationWorkflowCommandDto(
            PipeProtocolConstants.LocalAutomationWorkflowSchemaVersion,
            new AutomationPlanProposalDto(
                proposalId,
                "open notepad",
                AutomationIntentLanguageDto.English,
                new AutomationTriggerProposalDto(
                    AutomationPlanTriggerKindDto.Press,
                    DeviceId,
                    0x4f,
                    0x61,
                    false),
                [
                    new AutomationPlanStepDto(
                        Guid.NewGuid(),
                        AutomationPlanActionTypeDto.OpenNotepad,
                        AutomationPlanRunModeDto.Sequential,
                        10_000,
                        []),
                ],
                AutomationExecutionPolicyDto.IgnoreWhileRunningAndStopOnFailure,
                [AutomationPermissionRequirementDto.LaunchApplication],
                [],
                [AutomationPlanWarningDto.ForegroundKeyNotSuppressed],
                1m,
                "Open Notepad."),
            proposalId,
            Guid.NewGuid(),
            0,
            Guid.NewGuid(),
            Guid.NewGuid(),
            0,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Timestamp);
    }

    private static KeyBinding CreateDomainBinding(Guid id) => new(
        id,
        DeviceId,
        new KeyTrigger(0x4f, 0x61, false, KeyTransition.Down, KeyModifiers.NumLock),
        LaunchApplicationAction.CreateNotepad());

    private sealed class HandlerFixture : IAsyncDisposable
    {
        private readonly AgentInputQueue inputQueue = new();
        private readonly AgentActionQueue actionQueue;
        private readonly AgentDiagnosticsState diagnostics = new();

        internal HandlerFixture(
            bool localWorkflowEnabled = false,
            LocalAutomationWorkflowStatus workflowStatus = LocalAutomationWorkflowStatus.Promoted)
        {
            actionQueue = new AgentActionQueue(RuntimeState);
            InputSource = new RawInputKeyboardSource(inputQueue.Channel.Writer);
            GlobalKeyOverride = new GlobalKeyOverrideCoordinator(
                new FakeGlobalKeyOverrideHook(),
                RuntimeState);
            var snapshotFactory = new AgentSnapshotFactory(
                RuntimeState,
                BindingRepository,
                AutomationProfileRepository,
                DeviceSettingsStore,
                InputSource,
                inputQueue,
                actionQueue,
                diagnostics,
                GlobalKeyOverride);
            WorkflowService = new FakeLocalAutomationWorkflowCommandService(workflowStatus);
            Handler = new AgentRequestHandler(
                RuntimeState,
                BindingRepository,
                AutomationProfileRepository,
                AppSettingsStore,
                DeviceSettingsStore,
                new JsonKeyboardLayoutRepository(),
                InputSource,
                snapshotFactory,
                actionQueue,
                diagnostics,
                GlobalKeyOverride,
                new AgentFeatureOptions(localWorkflowEnabled),
                WorkflowService,
                NullLogger<AgentRequestHandler>.Instance);
        }

        internal InMemoryRuntimeStateStore RuntimeState { get; } = new();

        internal FakeBindingRepository BindingRepository { get; } = new();

        internal FakeAutomationProfileRepository AutomationProfileRepository { get; } = new();

        internal FakeAppSettingsStore AppSettingsStore { get; } = new();

        internal FakeDeviceSettingsStore DeviceSettingsStore { get; } = new();

        internal RawInputKeyboardSource InputSource { get; }

        internal GlobalKeyOverrideCoordinator GlobalKeyOverride { get; }

        internal AgentRequestHandler Handler { get; }

        internal FakeLocalAutomationWorkflowCommandService WorkflowService { get; }

        public async ValueTask DisposeAsync()
        {
            actionQueue.Dispose();
            await InputSource.DisposeAsync();
        }
    }

    private sealed class FakeGlobalKeyOverrideHook : IGlobalKeyOverrideHook
    {
        private readonly Channel<GlobalKeyOverrideEvent> events = Channel.CreateUnbounded<GlobalKeyOverrideEvent>();

        public bool IsAvailable => true;

        public ChannelReader<GlobalKeyOverrideEvent> Events => events.Reader;

        public long DroppedEventCount => 0;

        public void Start()
        {
        }

        public void Configure(bool enabled, IEnumerable<GlobalKeyOverrideKey> keys)
        {
            _ = enabled;
            _ = keys;
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeLocalAutomationWorkflowCommandService(
        LocalAutomationWorkflowStatus status) : IAgentLocalAutomationWorkflowCommandService
    {
        internal int CallCount { get; private set; }

        public Task<LocalAutomationWorkflowResult> ExecuteAsync(
            LocalAutomationWorkflowCommandDto command,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(new LocalAutomationWorkflowResult(status));
        }
    }

    private sealed class FakeDeviceSettingsStore : IDeviceSettingsStore
    {
        private readonly Dictionary<string, DeviceSettings> settings = new(StringComparer.Ordinal);

        public Task<IReadOnlyDictionary<string, DeviceSettings>> GetForDevicesAsync(
            IEnumerable<string> deviceIds,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyDictionary<string, DeviceSettings> result = deviceIds.Distinct(StringComparer.Ordinal)
                .ToDictionary(
                    id => id,
                    id => settings.TryGetValue(id, out var value)
                        ? value
                        : new DeviceSettings(id, null, "standalone-numpad"),
                    StringComparer.Ordinal);
            return Task.FromResult(result);
        }

        public Task SetNicknameAsync(string deviceId, string? nickname, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = settings.GetValueOrDefault(deviceId)
                ?? new DeviceSettings(deviceId, null, "standalone-numpad");
            settings[deviceId] = current with { Nickname = nickname };
            return Task.CompletedTask;
        }

        public Task SetLayoutAsync(string deviceId, string layoutId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = settings.GetValueOrDefault(deviceId)
                ?? new DeviceSettings(deviceId, null, "standalone-numpad");
            settings[deviceId] = current with { LayoutId = layoutId };
            return Task.CompletedTask;
        }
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

    private sealed class FakeAutomationProfileRepository : IAutomationProfileRepository
    {
        private static readonly Guid ProfileId = Guid.Parse("3e2ba02f-26d1-4977-ae94-93a40a79187e");
        private static readonly Guid LayerId = Guid.Parse("a0886261-e82a-4677-9f0c-7f18406778f4");
        private readonly AutomationProfileCatalog catalog = new(
            [new AutomationProfile(
                AutomationProfile.CurrentVersion,
                ProfileId,
                "Local profile",
                [new AutomationLayer(LayerId, "Default", [])],
                LayerId,
                LayerId,
                1)],
            ProfileId);

        internal int SwitchLayerCallCount { get; private set; }

        public Task<AutomationProfileCatalog> GetAllAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(catalog);
        }

        public Task<AutomationProfileWriteResult> CreateProfileAsync(string name, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> RenameProfileAsync(Guid profileId, string name, long expectedRevision, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> DeleteProfileAsync(Guid profileId, long expectedRevision, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> SelectProfileAsync(Guid profileId, long expectedRevision, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> CreateLayerAsync(Guid profileId, string name, long expectedRevision, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> RenameLayerAsync(Guid profileId, Guid layerId, string name, long expectedRevision, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> DeleteLayerAsync(Guid profileId, Guid layerId, long expectedRevision, CancellationToken cancellationToken) => Result(cancellationToken);
        public Task<AutomationProfileWriteResult> SwitchLayerAsync(Guid profileId, Guid layerId, long expectedRevision, CancellationToken cancellationToken)
        {
            SwitchLayerCallCount++;
            return Result(cancellationToken);
        }

        private Task<AutomationProfileWriteResult> Result(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new AutomationProfileWriteResult(AutomationProfileWriteStatus.Succeeded, catalog));
        }
    }
}
