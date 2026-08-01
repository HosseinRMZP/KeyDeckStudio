using System.Diagnostics;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.Application.Tests;

public sealed class PipeProtocolTests
{
    [Fact]
    public void ExplicitInstanceNamesAreIsolatedAndValidated()
    {
        const string instanceId = "integration_0123";
        using var currentProcess = Process.GetCurrentProcess();

        Assert.Equal(
            $"{PipeProtocolConstants.PipeName}.session_{currentProcess.SessionId}.{instanceId}",
            LocalInstanceNames.CreatePipeName(instanceId));
        Assert.Equal(
            $@"Local\KeyDeckStudio.Agent.v1.{instanceId}",
            LocalInstanceNames.CreateMutexName("Agent", instanceId));
        Assert.Throws<ArgumentException>(() => LocalInstanceNames.CreatePipeName("invalid/name"));
        Assert.Throws<ArgumentException>(() => LocalInstanceNames.CreateMutexName("Unknown", instanceId));
    }

    [Fact]
    public async Task RequestFramingAndJsonRoundTrips()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SetMode,
            Mode: GlobalOperatingModeDto.Disabled);
        var json = PipeJsonProtocol.SerializeRequest(request);

        await using var stream = new MemoryStream();
        await PipeMessageFraming.WriteAsync(stream, json, TestContext.Current.CancellationToken);
        stream.Position = 0;

        var framedJson = await PipeMessageFraming.ReadAsync(stream, TestContext.Current.CancellationToken);
        var roundTripped = PipeJsonProtocol.DeserializeRequest(framedJson);

        Assert.Equal(request, roundTripped);
    }

    [Fact]
    public void GlobalKeyOverrideRequestRoundTripsExactState()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SetGlobalKeyOverride,
            GlobalKeyOverrideEnabled: true);

        var roundTripped = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.True(roundTripped.GlobalKeyOverrideEnabled);
    }

    [Fact]
    public void GlobalKeyOverrideRequestRequiresOnlyEnabledState()
    {
        var missingState = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SetGlobalKeyOverride);
        var unexpectedPayload = missingState with
        {
            GlobalKeyOverrideEnabled = true,
            DeviceId = "keyboard",
        };

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(missingState));
        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(unexpectedPayload));
    }

    [Fact]
    public async Task ResponseFramingAndJsonRoundTrips()
    {
        var response = AgentResponse.CreateFailure(Guid.NewGuid(), "device.not-found", "The selected device is unavailable.");
        var json = PipeJsonProtocol.SerializeResponse(response);

        await using var stream = new MemoryStream();
        await PipeMessageFraming.WriteAsync(stream, json, TestContext.Current.CancellationToken);
        stream.Position = 0;

        var framedJson = await PipeMessageFraming.ReadAsync(stream, TestContext.Current.CancellationToken);
        var roundTripped = PipeJsonProtocol.DeserializeResponse(framedJson);

        Assert.Equal(response, roundTripped);
    }

    [Fact]
    public void AuxiliaryDeviceFlagRoundTripsInSnapshot()
    {
        var device = new DeviceDto(
            "kbd_auxiliary",
            "Auxiliary keyboard interface",
            Nickname: null,
            LayoutId: "standalone-numpad",
            VendorId: 0x0b05,
            ProductId: 0x1847,
            SerialNumber: null,
            KeyboardType: "Windows keyboard",
            LastSeen: DateTimeOffset.UtcNow,
            IsConnected: true,
            IsAuxiliary: true);
        var snapshot = new AgentSnapshotDto(
            GlobalOperatingModeDto.Enabled,
            SelectedDeviceId: null,
            IsCaptureActive: false,
            CaptureExpiresAt: null,
            CapturedKey: null,
            Devices: [device],
            Bindings: [],
            Diagnostics: new DiagnosticDto(
                Environment.ProcessId,
                InputRegistered: true,
                QueueLength: 0,
                DroppedInputEvents: 0,
                ActionQueueLength: 0,
                DroppedActions: 0,
                LastKeyEvent: null,
                PressedKeys: [],
                InputSequence: 0,
                LastNonRepeatKeyDownSequence: 0,
                LastNonRepeatKeyDown: null,
                LastActionResult: null,
                RecentError: null));
        var response = AgentResponse.CreateSuccess(Guid.NewGuid(), snapshot);

        var roundTripped = PipeJsonProtocol.DeserializeResponse(PipeJsonProtocol.SerializeResponse(response));

        Assert.True(Assert.Single(roundTripped.Snapshot!.Devices).IsAuxiliary);
    }

    [Fact]
    public async Task OversizedWritePayloadIsRejected()
    {
        var payload = new byte[PipeProtocolConstants.MaximumMessageBytes + 1];
        await using var stream = new MemoryStream();

        await Assert.ThrowsAsync<InvalidDataException>(
            () => PipeMessageFraming.WriteAsync(stream, payload, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TruncatedReadPayloadIsRejected()
    {
        byte[] truncatedFrame = [4, 0, 0, 0, 1, 2];
        await using var stream = new MemoryStream(truncatedFrame);

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => PipeMessageFraming.ReadAsync(stream, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void InvalidSnapshotEnumsAreRejectedBeforeSerialization()
    {
        var snapshot = new AgentSnapshotDto(
            (GlobalOperatingModeDto)999,
            SelectedDeviceId: null,
            IsCaptureActive: false,
            CaptureExpiresAt: null,
            CapturedKey: null,
            Devices: [],
            Bindings: [],
            Diagnostics: new DiagnosticDto(
                AgentProcessId: Environment.ProcessId,
                InputRegistered: true,
                QueueLength: 0,
                DroppedInputEvents: 0,
                ActionQueueLength: 0,
                DroppedActions: 0,
                LastKeyEvent: null,
                PressedKeys: [],
                InputSequence: 0,
                LastNonRepeatKeyDownSequence: 0,
                LastNonRepeatKeyDown: null,
                LastActionResult: new ActionResultDto((ActionExecutionStatusDto)999, "invalid", ErrorCode: null),
                RecentError: null));
        var response = AgentResponse.CreateSuccess(Guid.NewGuid(), snapshot);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeResponse(response));
    }

    [Fact]
    public void UnknownRequestKindIsRejectedBeforeSerialization()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            (AgentRequestKind)999);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void PayloadForDifferentOperationIsRejectedBeforeSerialization()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.GetSnapshot,
            DeviceId: "kbd_unexpected_payload");

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void VersionedLayerSwitchRoundTrips()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SwitchAutomationLayer,
            ProfileId: Guid.NewGuid(),
            LayerId: Guid.NewGuid(),
            ExpectedRevision: 7);

        var actual = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(request, actual);
    }

    [Fact]
    public void LayerSwitchWithoutExpectedRevisionIsRejected()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SwitchAutomationLayer,
            ProfileId: Guid.NewGuid(),
            LayerId: Guid.NewGuid());

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void SelfVersionedLocalWorkflowRoundTripsWithoutChangingProtocolV9()
    {
        var command = CreateLocalWorkflowCommand();
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SubmitLocalAutomationWorkflow,
            LocalAutomationWorkflow: command);

        var actual = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(PipeProtocolConstants.CurrentVersion, actual.ProtocolVersion);
        Assert.Equal(PipeProtocolConstants.LocalAutomationWorkflowSchemaVersion, actual.LocalAutomationWorkflow!.SchemaVersion);
        Assert.Equal(command.Proposal.ProposalId, actual.LocalAutomationWorkflow.Proposal.ProposalId);
        Assert.Single(actual.LocalAutomationWorkflow.Proposal.Steps);
    }

    [Fact]
    public void UnsupportedLocalWorkflowSchemaIsRejected()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SubmitLocalAutomationWorkflow,
            LocalAutomationWorkflow: CreateLocalWorkflowCommand() with { SchemaVersion = 99 });

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void OversizedTransientAutomationIntentIsRejected()
    {
        var command = CreateLocalWorkflowCommand();
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SubmitLocalAutomationWorkflow,
            LocalAutomationWorkflow: command with
            {
                Proposal = command.Proposal with
                {
                    OriginalUserText = new string('x', PipeProtocolConstants.MaximumAutomationIntentTextLength + 1),
                },
            });

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void InvalidLocalWorkflowIdentifiersRevisionsAndProposalFieldsAreRejected()
    {
        var valid = CreateLocalWorkflowCommand();
        LocalAutomationWorkflowCommandDto[] invalid =
        [
            valid with { PlanId = Guid.Empty },
            valid with { ExpectedPlanRevision = -1 },
            valid with { Proposal = valid.Proposal with { HumanReadableSummary = " " } },
            valid with
            {
                Proposal = valid.Proposal with
                {
                    RequiredPermissions = [],
                    Steps =
                    [
                        valid.Proposal.Steps[0] with
                        {
                            ActionType = AutomationPlanActionTypeDto.OpenApplication,
                            ApplicationReferenceId = "app_reviewed",
                        },
                    ],
                },
            },
        ];

        foreach (var command in invalid)
        {
            var request = new AgentRequest(
                PipeProtocolConstants.CurrentVersion,
                Guid.NewGuid(),
                AgentRequestKind.SubmitLocalAutomationWorkflow,
                LocalAutomationWorkflow: command);
            Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
        }
    }

    [Fact]
    public void AutomationCatalogRoundTripsInSnapshot()
    {
        var profileId = Guid.NewGuid();
        var layerId = Guid.NewGuid();
        var snapshot = new AgentSnapshotDto(
            GlobalOperatingModeDto.Enabled,
            null,
            false,
            null,
            null,
            [],
            [],
            new DiagnosticDto(
                Environment.ProcessId, true, 0, 0, 0, 0, null, [], 0, 0, null, null, null),
            new AutomationCatalogDto(
                profileId,
                [new AutomationProfileDto(
                    profileId,
                    "Gaming",
                    1,
                    4,
                    layerId,
                    layerId,
                    [new AutomationLayerDto(layerId, "Default", true, 2)])]));

        var response = AgentResponse.CreateSuccess(Guid.NewGuid(), snapshot);
        var actual = PipeJsonProtocol.DeserializeResponse(PipeJsonProtocol.SerializeResponse(response));

        Assert.Equal(profileId, actual.Snapshot!.Automation!.SelectedProfileId);
        Assert.Equal("Gaming", Assert.Single(actual.Snapshot.Automation.Profiles).Name);
    }

    private static LocalAutomationWorkflowCommandDto CreateLocalWorkflowCommand()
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
                    "kbd_test",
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
            new DateTimeOffset(2026, 7, 23, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void ExplicitApplicationBindingRoundTripsWithBoundedAbsolutePath()
    {
        var executablePath = Path.Combine(AppContext.BaseDirectory, "ApprovedApp.exe");
        var request = CreateApplicationBindingRequest(executablePath);

        var json = PipeJsonProtocol.SerializeRequest(request);
        var roundTripped = PipeJsonProtocol.DeserializeRequest(json);

        Assert.Equal(request, roundTripped);
        Assert.Equal(executablePath, roundTripped.Binding!.ExecutablePath);
    }

    [Theory]
    [InlineData("relative.exe")]
    [InlineData(@"\\server\share\remote.exe")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    [InlineData(@"C:\Apps\not-a-program.txt")]
    public void UnsafeApplicationBindingPathIsRejected(string executablePath)
    {
        var request = CreateApplicationBindingRequest(executablePath);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void ExplicitAudioBindingRoundTripsWithLocalPath()
    {
        var audioPath = Path.Combine(AppContext.BaseDirectory, "voice.wav");
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SaveAudioBinding,
            Binding: new BindingDto(
                Guid.NewGuid(),
                "kbd_audio_test",
                new KeyTriggerDto(0x51, 0x63, false, KeyTransitionDto.Down, KeyModifiersDto.None),
                BindingActionKindDto.Audio,
                IsEnabled: true,
                AllowRepeat: false,
                AudioFilePath: audioPath));

        var roundTripped = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(audioPath, roundTripped.Binding!.AudioFilePath);
    }

    [Theory]
    [InlineData(LocalMediaKindDto.Audio, "aud_11111111111111111111111111111111")]
    [InlineData(LocalMediaKindDto.Video, "vid_22222222222222222222222222222222")]
    public void ControlledMediaBindingRoundTripsExactKindAndReference(
        LocalMediaKindDto kind,
        string referenceId)
    {
        var request = CreateControlledMediaBindingRequest(kind, referenceId);

        var roundTripped = PipeJsonProtocol.DeserializeRequest(
            PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(AgentRequestKind.SaveControlledMediaBinding, roundTripped.Kind);
        Assert.Equal(BindingActionKindDto.ControlledMedia, roundTripped.Binding!.ActionKind);
        Assert.Equal(kind, roundTripped.Binding.MediaKind);
        Assert.Equal(referenceId, roundTripped.Binding.MediaReferenceId);
    }

    [Theory]
    [InlineData(LocalMediaKindDto.Audio, "vid_11111111111111111111111111111111")]
    [InlineData(LocalMediaKindDto.Video, "aud_11111111111111111111111111111111")]
    [InlineData(LocalMediaKindDto.Audio, "aud_not-valid")]
    public void ControlledMediaBindingRejectsMismatchedOrMalformedReference(
        LocalMediaKindDto kind,
        string referenceId)
    {
        Assert.Throws<InvalidDataException>(() =>
            PipeJsonProtocol.SerializeRequest(
                CreateControlledMediaBindingRequest(kind, referenceId)));
    }

    private static AgentRequest CreateControlledMediaBindingRequest(
        LocalMediaKindDto kind,
        string referenceId) =>
        new(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SaveControlledMediaBinding,
            Binding: new BindingDto(
                Guid.NewGuid(),
                "kbd_controlled_media",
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
                MediaKind: kind));

    [Fact]
    public void ExplicitTextBindingRoundTripsWithBoundedUnicodeText()
    {
        const string text = "سلام، این متن با کیبورد اضافی نوشته شد.";
        var request = CreateTextBindingRequest(text);

        var roundTripped = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(text, roundTripped.Binding!.TextValue);
    }

    [Fact]
    public void TargetBoundNotepadTextBindingRoundTripsExactText()
    {
        const string text = "target-bound text";
        var request = CreateNotepadTextBindingRequest(text);

        var roundTripped = PipeJsonProtocol.DeserializeRequest(
            PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(AgentRequestKind.SaveNotepadTextBinding, roundTripped.Kind);
        Assert.Equal(BindingActionKindDto.NotepadText, roundTripped.Binding!.ActionKind);
        Assert.Equal(text, roundTripped.Binding.TextValue);
        Assert.Null(roundTripped.Binding.SequenceActions);
    }

    [Fact]
    public void TargetBoundNotepadTextCannotBeNestedInSequence()
    {
        var request = CreateSequenceBindingRequest(
        [
            new SequenceActionDto(BindingActionKindDto.NotepadText, TextValue: "unsafe nesting"),
            new SequenceActionDto(BindingActionKindDto.Notepad),
        ]);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Theory]
    [InlineData("")]
    [InlineData("line one\nline two")]
    public void InvalidTextBindingIsRejected(string text)
    {
        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(CreateTextBindingRequest(text)));
    }

    [Fact]
    public void OversizedTextBindingIsRejected()
    {
        Assert.Throws<InvalidDataException>(() =>
            PipeJsonProtocol.SerializeRequest(CreateTextBindingRequest(new string('x', 501))));
    }

    [Fact]
    public void WebsiteBindingRoundTripsWithNormalizedHttpsUrl()
    {
        var request = CreateWebsiteBindingRequest("https://example.com/path?q=1");

        var roundTripped = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal("https://example.com/path?q=1", roundTripped.Binding!.WebsiteUrl);
    }

    [Theory]
    [InlineData("http://example.com/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:secret@example.com/")]
    [InlineData("https://example.com")]
    public void UnapprovedOrUnnormalizedWebsiteUrlIsRejected(string url)
    {
        Assert.Throws<InvalidDataException>(() =>
            PipeJsonProtocol.SerializeRequest(CreateWebsiteBindingRequest(url)));
    }

    [Fact]
    public void SequenceBindingRoundTripsWithReviewedLeafActions()
    {
        var request = CreateSequenceBindingRequest(
        [
            new SequenceActionDto(BindingActionKindDto.Text, TextValue: "sequence text"),
            new SequenceActionDto(BindingActionKindDto.Delay, DelayMilliseconds: 500),
            new SequenceActionDto(BindingActionKindDto.Notepad),
        ]);

        var roundTripped = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(request.ProtocolVersion, roundTripped.ProtocolVersion);
        Assert.Equal(request.RequestId, roundTripped.RequestId);
        Assert.Equal(request.Kind, roundTripped.Kind);
        Assert.Equal(request.Binding!.Id, roundTripped.Binding!.Id);
        Assert.Equal(request.Binding.Trigger, roundTripped.Binding.Trigger);
        Assert.Equal(
            request.Binding.SequenceActions,
            roundTripped.Binding.SequenceActions,
            SequenceActionDtoComparer.Instance);
    }

    [Fact]
    public void NestedSequenceActionIsRejected()
    {
        var request = CreateSequenceBindingRequest(
        [
            new SequenceActionDto(BindingActionKindDto.Sequence),
            new SequenceActionDto(BindingActionKindDto.Notepad),
        ]);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void TextAfterFirstSequenceStepIsRejected()
    {
        var request = CreateSequenceBindingRequest(
        [
            new SequenceActionDto(BindingActionKindDto.Notepad),
            new SequenceActionDto(BindingActionKindDto.Text, TextValue: "unsafe position"),
        ]);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void ReviewedNotepadDelayTextSequenceRoundTripsInExactOrder()
    {
        var request = CreateSequenceBindingRequest(
        [
            new SequenceActionDto(BindingActionKindDto.Notepad),
            new SequenceActionDto(BindingActionKindDto.Delay, DelayMilliseconds: 750),
            new SequenceActionDto(BindingActionKindDto.Text, TextValue: "reviewed text"),
        ]);

        var roundTripped = PipeJsonProtocol.DeserializeRequest(PipeJsonProtocol.SerializeRequest(request));

        Assert.Equal(
            request.Binding!.SequenceActions,
            roundTripped.Binding!.SequenceActions,
            SequenceActionDtoComparer.Instance);
    }

    [Theory]
    [InlineData(49)]
    [InlineData(10_001)]
    public void DelayOutsideBoundaryIsRejected(int milliseconds)
    {
        var request = CreateSequenceBindingRequest(
        [
            new SequenceActionDto(BindingActionKindDto.Delay, DelayMilliseconds: milliseconds),
            new SequenceActionDto(BindingActionKindDto.Notepad),
        ]);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    private static AgentRequest CreateApplicationBindingRequest(string executablePath) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        AgentRequestKind.SaveApplicationBinding,
        Binding: new BindingDto(
            Guid.NewGuid(),
            "kbd_application_test",
            new KeyTriggerDto(
                ScanCode: 0x50,
                VirtualKey: 0x62,
                IsExtended: false,
                KeyTransitionDto.Down,
                KeyModifiersDto.None),
            BindingActionKindDto.Application,
            IsEnabled: true,
            AllowRepeat: false,
            ExecutablePath: executablePath));

    private static AgentRequest CreateTextBindingRequest(string text) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        AgentRequestKind.SaveTextBinding,
        Binding: new BindingDto(
            Guid.NewGuid(),
            "kbd_text_test",
            new KeyTriggerDto(
                ScanCode: 0x4B,
                VirtualKey: 0x64,
                IsExtended: false,
                KeyTransitionDto.Down,
                KeyModifiersDto.None),
            BindingActionKindDto.Text,
            IsEnabled: true,
            AllowRepeat: false,
            TextValue: text));

    private static AgentRequest CreateNotepadTextBindingRequest(string text) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        AgentRequestKind.SaveNotepadTextBinding,
        Binding: new BindingDto(
            Guid.NewGuid(),
            "kbd_notepad_text_test",
            new KeyTriggerDto(
                ScanCode: 0x4C,
                VirtualKey: 0x65,
                IsExtended: false,
                KeyTransitionDto.Down,
                KeyModifiersDto.None),
            BindingActionKindDto.NotepadText,
            IsEnabled: true,
            AllowRepeat: false,
            TextValue: text));

    private static AgentRequest CreateSequenceBindingRequest(IReadOnlyList<SequenceActionDto> actions) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        AgentRequestKind.SaveSequenceBinding,
        Binding: new BindingDto(
            Guid.NewGuid(),
            "kbd_sequence_test",
            new KeyTriggerDto(
                ScanCode: 0x4C,
                VirtualKey: 0x65,
                IsExtended: false,
                KeyTransitionDto.Up,
                KeyModifiersDto.NumLock),
            BindingActionKindDto.Sequence,
            IsEnabled: true,
            AllowRepeat: false,
            SequenceActions: actions));

    private static AgentRequest CreateWebsiteBindingRequest(string url) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        AgentRequestKind.SaveWebsiteBinding,
        Binding: new BindingDto(
            Guid.NewGuid(),
            "kbd_website_test",
            new KeyTriggerDto(0x4D, 0x66, false, KeyTransitionDto.Down, KeyModifiersDto.None),
            BindingActionKindDto.Website,
            IsEnabled: true,
            AllowRepeat: false,
            WebsiteUrl: url));

    private sealed class SequenceActionDtoComparer : IEqualityComparer<SequenceActionDto>
    {
        internal static SequenceActionDtoComparer Instance { get; } = new();

        public bool Equals(SequenceActionDto? x, SequenceActionDto? y) => x == y;

        public int GetHashCode(SequenceActionDto obj) => obj.GetHashCode();
    }
}
