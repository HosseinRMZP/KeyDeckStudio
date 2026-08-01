using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Application.SmartActions;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;

namespace KeyDeckStudio.IntegrationTests;

public sealed class DesignerCommandStateTests
{
    [Fact]
    public async Task AvailableGlobalKeyOverrideCanBeEnabledFromQuickSetup()
    {
        AgentRequest? toggleRequest = null;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (request.Kind == AgentRequestKind.SetGlobalKeyOverride)
            {
                toggleRequest = request;
                return Task.FromResult(AgentResponse.CreateSuccess(
                    request.RequestId,
                    Snapshot(
                        GlobalOperatingModeDto.Enabled,
                        globalKeyOverrideAvailable: true,
                        globalKeyOverrideEnabled: true)));
            }

            return Task.FromResult(AgentResponse.CreateSuccess(
                request.RequestId,
                Snapshot(
                    GlobalOperatingModeDto.Enabled,
                    globalKeyOverrideAvailable: true,
                    globalKeyOverrideEnabled: false)));
        });
        using var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        Assert.True(await viewModel.TryRefreshAsync());
        Assert.True(viewModel.ToggleGlobalKeyOverrideCommand.CanExecute(null));
        viewModel.ToggleGlobalKeyOverrideCommand.Execute(null);
        await WaitUntilAsync(() => viewModel.IsGlobalKeyOverrideEnabled, TestContext.Current.CancellationToken);

        Assert.True(toggleRequest!.GlobalKeyOverrideEnabled);
        Assert.Equal("TURN OFF KEY OVERRIDE", viewModel.GlobalKeyOverrideButtonText);
    }

    [Fact]
    public async Task DisposingViewModelCancelsPendingPollWithoutFalseDisconnect()
    {
        var pollStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new ScriptedAgentClient(async (_, cancellationToken) =>
        {
            pollStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Cancellation should stop the request.");
        });
        var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        var poll = viewModel.TryRefreshAsync();
        await pollStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        viewModel.Dispose();

        Assert.False(await poll);
        Assert.True(viewModel.IsAgentAvailable);
        Assert.Equal("None", viewModel.RecentErrorText);
        Assert.False(viewModel.IsSnapshotPollInFlight);
    }

    [Fact]
    public async Task LatePollResponseAfterViewModelDisposalIsIgnored()
    {
        var pollStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePoll = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new ScriptedAgentClient(async (request, _) =>
        {
            pollStarted.TrySetResult();
            await releasePoll.Task;
            return AgentResponse.CreateSuccess(request.RequestId, Snapshot(GlobalOperatingModeDto.Enabled));
        });
        var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        var poll = viewModel.TryRefreshAsync();
        await pollStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        viewModel.Dispose();
        releasePoll.SetResult();

        Assert.True(await poll);
        Assert.Equal("Unknown", viewModel.CurrentModeText);
        Assert.False(viewModel.IsSnapshotPollInFlight);
    }

    [Fact]
    public async Task LateForegroundResponseAfterViewModelDisposalIsIgnored()
    {
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRequest = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new ScriptedAgentClient(async (request, _) =>
        {
            requestStarted.TrySetResult();
            await releaseRequest.Task;
            return AgentResponse.CreateSuccess(request.RequestId, Snapshot(GlobalOperatingModeDto.Enabled));
        });
        var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        viewModel.EnableCommand.Execute(null);
        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        viewModel.Dispose();
        releaseRequest.SetResult();
        await WaitUntilAsync(() => !viewModel.IsModeChangePending, TestContext.Current.CancellationToken);

        Assert.Equal("Unknown", viewModel.CurrentModeText);
        Assert.False(viewModel.IsForegroundRequestPending);
    }

    [Fact]
    public async Task SnapshotTimeoutReleasesOwnershipAndLaterPollReconnects()
    {
        var requestCount = 0;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (Interlocked.Increment(ref requestCount) == 1)
            {
                throw new TimeoutException("simulated snapshot timeout");
            }

            return Task.FromResult(
                AgentResponse.CreateSuccess(request.RequestId, Snapshot(GlobalOperatingModeDto.Enabled)));
        });
        using var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        Assert.False(await viewModel.TryRefreshAsync());
        Assert.False(viewModel.IsAgentAvailable);
        Assert.False(viewModel.IsSnapshotPollInFlight);

        Assert.True(await viewModel.TryRefreshAsync());
        Assert.True(viewModel.IsAgentAvailable);
        Assert.Equal("Enabled", viewModel.CurrentModeText);
        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task AgentClientDisposalCancelsPendingConnectWithoutGateRace()
    {
        var previousInstanceId = Environment.GetEnvironmentVariable(LocalInstanceNames.InstanceIdEnvironmentVariable);
        Environment.SetEnvironmentVariable(
            LocalInstanceNames.InstanceIdEnvironmentVariable,
            $"dispose_{Guid.NewGuid():N}");
        var client = new AgentClient();
        try
        {
            var request = new AgentRequest(
                PipeProtocolConstants.CurrentVersion,
                Guid.NewGuid(),
                AgentRequestKind.GetSnapshot);
            var pendingRequest = client.SendAsync(request, TestContext.Current.CancellationToken);
            await Task.Yield();

            client.Dispose();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pendingRequest);
            await Assert.ThrowsAsync<ObjectDisposedException>(
                async () => await client.SendAsync(request, TestContext.Current.CancellationToken));
            client.Dispose();
        }
        finally
        {
            client.Dispose();
            Environment.SetEnvironmentVariable(LocalInstanceNames.InstanceIdEnvironmentVariable, previousInstanceId);
        }
    }

    [Fact]
    public async Task OlderSnapshotPollCannotOverwriteForegroundModeResponse()
    {
        var pollStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePoll = new TaskCompletionSource<AgentSnapshotDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new ScriptedAgentClient(async (request, cancellationToken) =>
        {
            if (request.Kind == AgentRequestKind.GetSnapshot)
            {
                pollStarted.TrySetResult();
                return AgentResponse.CreateSuccess(
                    request.RequestId,
                    await releasePoll.Task.WaitAsync(cancellationToken));
            }

            Assert.Equal(AgentRequestKind.SetMode, request.Kind);
            Assert.Equal(GlobalOperatingModeDto.Enabled, request.Mode);
            return AgentResponse.CreateSuccess(request.RequestId, Snapshot(GlobalOperatingModeDto.Enabled));
        });
        using var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        var poll = viewModel.TryRefreshAsync();
        await pollStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        viewModel.EnableCommand.Execute(null);
        await WaitUntilAsync(
            () => viewModel.ModeChangeRequestCount == 1 && !viewModel.IsModeChangePending,
            TestContext.Current.CancellationToken);
        Assert.Equal("Enabled", viewModel.CurrentModeText);

        releasePoll.SetResult(Snapshot(GlobalOperatingModeDto.Paused));
        Assert.True(await poll);

        Assert.Equal("Enabled", viewModel.CurrentModeText);
        Assert.False(viewModel.IsForegroundRequestPending);
        Assert.False(viewModel.IsSnapshotPollInFlight);
    }

    [Fact]
    public async Task SnapshotPollingAllowsOnlyOneInFlightRequest()
    {
        var pollStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePoll = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new ScriptedAgentClient(async (request, cancellationToken) =>
        {
            Assert.Equal(AgentRequestKind.GetSnapshot, request.Kind);
            pollStarted.TrySetResult();
            await releasePoll.Task.WaitAsync(cancellationToken);
            return AgentResponse.CreateSuccess(request.RequestId, Snapshot(GlobalOperatingModeDto.Enabled));
        });
        using var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        var firstPoll = viewModel.TryRefreshAsync();
        await pollStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        var skippedPoll = await viewModel.TryRefreshAsync();

        Assert.True(skippedPoll);
        Assert.Equal(1, client.RequestCount);
        Assert.True(viewModel.IsSnapshotPollInFlight);

        releasePoll.SetResult();
        Assert.True(await firstPoll);
        Assert.False(viewModel.IsSnapshotPollInFlight);
    }

    [Fact]
    public async Task ForegroundFailureReleasesOwnershipAndPollingCanReconnect()
    {
        var client = new ScriptedAgentClient((request, _) => request.Kind switch
        {
            AgentRequestKind.SetMode => throw new IOException("simulated disconnect"),
            AgentRequestKind.GetSnapshot => Task.FromResult(
                AgentResponse.CreateSuccess(request.RequestId, Snapshot(GlobalOperatingModeDto.Enabled))),
            _ => throw new InvalidOperationException($"Unexpected request: {request.Kind}"),
        });
        using var viewModel = CreateViewModel(client);
        viewModel.SetAgentAvailability(isAvailable: true);

        viewModel.PauseCommand.Execute(null);
        await WaitUntilAsync(
            () => viewModel.ModeChangeRequestCount == 1 && !viewModel.IsModeChangePending,
            TestContext.Current.CancellationToken);

        Assert.False(viewModel.IsAgentAvailable);
        Assert.False(viewModel.IsForegroundRequestPending);
        Assert.True(await viewModel.TryRefreshAsync());
        Assert.True(viewModel.IsAgentAvailable);
        Assert.Equal("Enabled", viewModel.CurrentModeText);
    }

    [Fact]
    public async Task DesignerDeletesPhysicalKeyBindingOnceWhenEditorTransitionDiffers()
    {
        const string deviceId = "regression-numpad";
        var bindingId = Guid.NewGuid();
        var binding = new BindingDto(
            bindingId,
            deviceId,
            new KeyTriggerDto(0x4F, 0x61, false, KeyTransitionDto.Up, KeyModifiersDto.None),
            BindingActionKindDto.Text,
            IsEnabled: true,
            AllowRepeat: false,
            TextValue: "test");
        var deleted = false;
        var deleteRequestCount = 0;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (request.Kind == AgentRequestKind.DeleteBinding)
            {
                Assert.Equal(bindingId, request.BindingId);
                Interlocked.Increment(ref deleteRequestCount);
                deleted = true;
            }

            return Task.FromResult(AgentResponse.CreateSuccess(
                request.RequestId,
                DesignerSnapshot(deviceId, deleted ? [] : [binding])));
        });
        using var viewModel = CreateViewModel(client);
        await viewModel.InitializeAsync(allowAgentLaunch: false);
        var key = Assert.Single(viewModel.KeyboardKeys, candidate =>
            candidate.Definition.ScanCode == 0x4F && !candidate.Definition.IsExtended);

        viewModel.SelectKeyboardKeyCommand.Execute(key);

        Assert.Equal(KeyTransitionDto.Down, viewModel.SelectedVisualTransition);
        Assert.True(viewModel.DeleteVisualBindingCommand.CanExecute(null));
        viewModel.DeleteVisualBindingCommand.Execute(null);
        await WaitUntilAsync(
            () => Volatile.Read(ref deleteRequestCount) == 1 && !viewModel.IsBindingMutationPending,
            TestContext.Current.CancellationToken);

        Assert.Empty(viewModel.Bindings);
        Assert.False(viewModel.DeleteVisualBindingCommand.CanExecute(null));
        viewModel.DeleteVisualBindingCommand.Execute(null);
        Assert.Equal(1, Volatile.Read(ref deleteRequestCount));
    }

    [Fact]
    public async Task UnchangedSnapshotPreservesSavedBindingButtonIdentity()
    {
        const string deviceId = "stable-binding-list";
        var binding = new BindingDto(
            Guid.NewGuid(),
            deviceId,
            new KeyTriggerDto(0x4F, 0x61, false, KeyTransitionDto.Down, KeyModifiersDto.None),
            BindingActionKindDto.Notepad,
            IsEnabled: true,
            AllowRepeat: false);
        var client = new ScriptedAgentClient((request, _) => Task.FromResult(
            AgentResponse.CreateSuccess(request.RequestId, DesignerSnapshot(deviceId, [binding]))));
        using var viewModel = CreateViewModel(client);
        await viewModel.InitializeAsync(allowAgentLaunch: false);
        var originalButtonContext = Assert.Single(viewModel.Bindings);

        Assert.True(await viewModel.TryRefreshAsync());

        Assert.Same(originalButtonContext, Assert.Single(viewModel.Bindings));
    }

    [Fact]
    public async Task ControlledMediaAssignmentUsesSelectedPhysicalKeyAndOpaqueReference()
    {
        const string deviceId = "controlled-media-device";
        const string referenceId = "aud_11111111111111111111111111111111";
        BindingDto? saved = null;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (request.Kind == AgentRequestKind.SaveControlledMediaBinding)
            {
                saved = request.Binding;
            }

            return Task.FromResult(AgentResponse.CreateSuccess(
                request.RequestId,
                DesignerSnapshot(deviceId, saved is null ? [] : [saved])));
        });
        using var viewModel = CreateViewModel(client);
        await viewModel.InitializeAsync(allowAgentLaunch: false);
        Assert.Contains("ready to listen", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);
        var key = Assert.Single(viewModel.KeyboardKeys, candidate =>
            candidate.Definition.ScanCode == 0x4F && !candidate.Definition.IsExtended);
        viewModel.SelectKeyboardKeyCommand.Execute(key);
        Assert.Contains("Target selected", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);

        Assert.True(await viewModel.AssignControlledMediaToSelectedKeyAsync(
            referenceId,
            KeyDeckStudio.Core.Media.LocalMediaKind.Audio));

        Assert.NotNull(saved);
        Assert.Equal(deviceId, saved.DeviceId);
        Assert.Equal((ushort)0x4F, saved.Trigger.ScanCode);
        Assert.Equal(BindingActionKindDto.ControlledMedia, saved.ActionKind);
        Assert.Equal(LocalMediaKindDto.Audio, saved.MediaKind);
        Assert.Equal(referenceId, saved.MediaReferenceId);
        Assert.Null(saved.AudioFilePath);
        Assert.Contains("playback pending", viewModel.SelectedKeyActionText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task QuickSetupWebsiteProposalSavesExactReviewedUrlToSelectedPhysicalKey()
    {
        const string deviceId = "quick-setup-website-device";
        const string url = "https://example.com/path?q=1";
        AgentRequest? savedRequest = null;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (request.Kind == AgentRequestKind.SaveWebsiteBinding)
            {
                savedRequest = request;
            }

            return Task.FromResult(AgentResponse.CreateSuccess(
                request.RequestId,
                DesignerSnapshot(deviceId, request.Binding is null ? [] : [request.Binding])));
        });
        using var viewModel = CreateViewModel(client);
        await viewModel.InitializeAsync(allowAgentLaunch: false);
        var key = Assert.Single(viewModel.KeyboardKeys, candidate =>
            candidate.Definition.ScanCode == 0x4F && !candidate.Definition.IsExtended);
        viewModel.SelectKeyboardKeyCommand.Execute(key);
        viewModel.SmartActionPrompt = $"سایت {url} را باز کن";

        viewModel.GenerateSmartActionCommand.Execute(null);
        Assert.Contains(url, viewModel.SmartProposalDetail, StringComparison.Ordinal);
        Assert.True(viewModel.ApplySmartProposalCommand.CanExecute(null));
        viewModel.ApplySmartProposalCommand.Execute(null);
        await WaitUntilAsync(
            () => savedRequest is not null && !viewModel.IsBindingMutationPending,
            TestContext.Current.CancellationToken);

        Assert.Equal(AgentRequestKind.SaveWebsiteBinding, savedRequest!.Kind);
        Assert.Equal(deviceId, savedRequest.Binding!.DeviceId);
        Assert.Equal((ushort)0x4F, savedRequest.Binding.Trigger.ScanCode);
        Assert.Equal(BindingActionKindDto.Website, savedRequest.Binding.ActionKind);
        Assert.Equal(url, savedRequest.Binding.WebsiteUrl);
        Assert.Null(savedRequest.Binding.ExecutablePath);
        Assert.Null(savedRequest.Binding.TextValue);
    }

    [Fact]
    public async Task QuickSetupNotepadTextProposalSavesExactTargetBoundAction()
    {
        const string deviceId = "quick-setup-targeted-notepad-device";
        const string text = "سلام دنیا";
        AgentRequest? savedRequest = null;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (request.Kind == AgentRequestKind.SaveNotepadTextBinding)
            {
                savedRequest = request;
            }

            return Task.FromResult(AgentResponse.CreateSuccess(
                request.RequestId,
                DesignerSnapshot(deviceId, request.Binding is null ? [] : [request.Binding])));
        });
        using var viewModel = CreateViewModel(client);
        await viewModel.InitializeAsync(allowAgentLaunch: false);
        var key = Assert.Single(viewModel.KeyboardKeys, candidate =>
            candidate.Definition.ScanCode == 0x4F && !candidate.Definition.IsExtended);
        viewModel.SelectKeyboardKeyCommand.Execute(key);
        viewModel.SmartActionPrompt = $"نوت پد را باز کن و بعد بنویس: {text}";

        viewModel.GenerateSmartActionCommand.Execute(null);
        Assert.Contains("exact new Notepad window", viewModel.SmartProposalDetail, StringComparison.Ordinal);
        Assert.Contains(text, viewModel.SmartProposalDetail, StringComparison.Ordinal);
        viewModel.ApplySmartProposalCommand.Execute(null);
        await WaitUntilAsync(
            () => savedRequest is not null && !viewModel.IsBindingMutationPending,
            TestContext.Current.CancellationToken);

        Assert.Equal(AgentRequestKind.SaveNotepadTextBinding, savedRequest!.Kind);
        Assert.Equal(BindingActionKindDto.NotepadText, savedRequest.Binding!.ActionKind);
        Assert.Equal(text, savedRequest.Binding.TextValue);
        Assert.Null(savedRequest.Binding.SequenceActions);
    }

    [Fact]
    public async Task QuickSetupReadinessTracksBoundedCaptureWithoutStartingHiddenWork()
    {
        const string deviceId = "quick-setup-readiness-device";
        var captureStarted = false;
        var client = new ScriptedAgentClient((request, _) =>
        {
            if (request.Kind == AgentRequestKind.BeginCapture)
            {
                captureStarted = true;
            }

            return Task.FromResult(AgentResponse.CreateSuccess(
                request.RequestId,
                DesignerSnapshot(deviceId, [], isCaptureActive: captureStarted)));
        });
        using var viewModel = CreateViewModel(client);

        await viewModel.InitializeAsync(allowAgentLaunch: false);

        Assert.Contains("ready to listen", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);
        Assert.Equal(1, client.RequestCount);
        viewModel.StartCaptureCommand.Execute(null);
        await WaitUntilAsync(
            () => viewModel.IsCaptureActive && !viewModel.IsCaptureCommandPending,
            TestContext.Current.CancellationToken);

        Assert.Contains("Listening", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);
        Assert.Equal(2, client.RequestCount);
    }

    [Fact]
    public void BindingEditorCommandsFailClosedAndTrackInputLimits()
    {
        using var agentClient = new AgentClient();
        using var viewModel = new MainViewModel(
            agentClient,
            new AgentProcessLauncher(),
            new JsonKeyboardLayoutRepository());

        Assert.False(viewModel.StartCaptureCommand.CanExecute(null));
        Assert.False(viewModel.CancelCaptureCommand.CanExecute(null));
        Assert.False(viewModel.SaveVisualBindingCommand.CanExecute(null));
        Assert.False(viewModel.SaveApplicationBindingCommand.CanExecute(null));
        Assert.False(viewModel.SaveAudioBindingCommand.CanExecute(null));
        Assert.False(viewModel.SaveTextBindingCommand.CanExecute(null));
        Assert.False(viewModel.SaveWebsiteBindingCommand.CanExecute(null));
        Assert.False(viewModel.DeleteVisualBindingCommand.CanExecute(null));
        Assert.False(viewModel.SaveSequenceCommand.CanExecute(null));
        Assert.False(viewModel.ClearSequenceCommand.CanExecute(null));
        Assert.Contains("Agent unavailable", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);

        viewModel.SetAgentAvailability(isAvailable: true);
        Assert.Contains("No physical keyboard", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);
        viewModel.SelectedDevice = new DeviceViewModel(new DeviceDto(
            "pending-device",
            "Pending keyboard",
            Nickname: null,
            LayoutId: "standalone-numpad",
            VendorId: 0x2516,
            ProductId: 0x017F,
            SerialNumber: null,
            KeyboardType: "Windows keyboard",
            LastSeen: DateTimeOffset.UtcNow,
            IsConnected: true));
        Assert.True(viewModel.IsDeviceSelectionPending);
        Assert.Contains("Confirming", viewModel.QuickSetupReadinessText, StringComparison.Ordinal);
        Assert.Contains("Waiting for Agent confirmation", viewModel.DeviceSelectionStatusText, StringComparison.Ordinal);
        Assert.False(viewModel.StartCaptureCommand.CanExecute(null));
        Assert.False(viewModel.SaveVisualBindingCommand.CanExecute(null));
        Assert.False(viewModel.RenameDeviceCommand.CanExecute(null));
        Assert.False(viewModel.AssignLayoutCommand.CanExecute(null));

        var pendingAttempt = viewModel.DeviceSelectionAttemptCount;
        viewModel.SetAgentAvailability(isAvailable: false);
        Assert.False(viewModel.IsAgentAvailable);
        Assert.False(viewModel.IsDeviceSelectionPending);
        Assert.False(viewModel.HasConfirmedSelectedDevice);
        Assert.Equal(pendingAttempt + 1, viewModel.DeviceSelectionAttemptCount);
        Assert.Contains("Agent unavailable", viewModel.DeviceSelectionStatusText, StringComparison.Ordinal);
        Assert.False(viewModel.EnableCommand.CanExecute(null));
        Assert.False(viewModel.PauseCommand.CanExecute(null));
        Assert.False(viewModel.DisableCommand.CanExecute(null));
        Assert.False(viewModel.IdentifyDeviceCommand.CanExecute(null));
        Assert.False(viewModel.SelectDeviceCardCommand.CanExecute(viewModel.SelectedDevice));

        viewModel.SequenceDelayText = "49";
        Assert.False(viewModel.AddSequenceDelayCommand.CanExecute(null));
        Assert.Contains("50 to 10000", viewModel.SequenceStatusText, StringComparison.Ordinal);
        viewModel.SequenceDelayText = "50";
        Assert.True(viewModel.AddSequenceDelayCommand.CanExecute(null));

        viewModel.TextToInsert = "\u0001";
        Assert.False(viewModel.AddSequenceTextCommand.CanExecute(null));
        Assert.False(viewModel.SaveTextBindingCommand.CanExecute(null));
        Assert.Contains("no control characters", viewModel.SequenceStatusText, StringComparison.Ordinal);
        viewModel.TextToInsert = "approved text";
        Assert.True(viewModel.AddSequenceTextCommand.CanExecute(null));
        viewModel.WebsiteUrl = "http://example.com/";
        Assert.False(viewModel.SaveWebsiteBindingCommand.CanExecute(null));

        for (var index = 0; index < 8; index++)
        {
            Assert.True(viewModel.AddSequenceNotepadCommand.CanExecute(null));
            viewModel.AddSequenceNotepadCommand.Execute(null);
        }

        Assert.Equal(8, viewModel.SequenceSteps.Count);
        Assert.False(viewModel.AddSequenceNotepadCommand.CanExecute(null));
        Assert.False(viewModel.AddSequenceDelayCommand.CanExecute(null));
        Assert.False(viewModel.AddSequenceTextCommand.CanExecute(null));
        Assert.True(viewModel.ClearSequenceCommand.CanExecute(null));
        Assert.False(viewModel.SaveSequenceCommand.CanExecute(null));

        viewModel.ClearSequenceCommand.Execute(null);
        Assert.Empty(viewModel.SequenceSteps);
        Assert.False(viewModel.ClearSequenceCommand.CanExecute(null));
        Assert.True(viewModel.AddSequenceNotepadCommand.CanExecute(null));
    }

    [Fact]
    public async Task AsyncCommandSuppressesRepeatedInvocationWhileRunning()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var invocationCount = 0;
        var command = new AsyncRelayCommand(async _ =>
        {
            Interlocked.Increment(ref invocationCount);
            started.SetResult();
            await release.Task;
        });

        command.Execute(null);
        await started.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);
        command.Execute(null);

        Assert.Equal(1, Volatile.Read(ref invocationCount));
        Assert.False(command.CanExecute(null));

        release.SetResult();
        for (var attempt = 0; attempt < 20 && !command.CanExecute(null); attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(command.CanExecute(null));
        Assert.Equal(1, Volatile.Read(ref invocationCount));
    }

    private static MainViewModel CreateViewModel(IAgentClient client) => new(
        client,
        new AgentProcessLauncher(),
        new JsonKeyboardLayoutRepository());

    private static AgentSnapshotDto Snapshot(
        GlobalOperatingModeDto mode,
        bool globalKeyOverrideAvailable = false,
        bool globalKeyOverrideEnabled = false) => new(
        mode,
        SelectedDeviceId: null,
        IsCaptureActive: false,
        CaptureExpiresAt: null,
        CapturedKey: null,
        Devices: [],
        Bindings: [],
        new DiagnosticDto(
            AgentProcessId: 1,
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
            RecentError: null),
        GlobalKeyOverrideAvailable: globalKeyOverrideAvailable,
        GlobalKeyOverrideEnabled: globalKeyOverrideEnabled);

    private static AgentSnapshotDto DesignerSnapshot(
        string deviceId,
        IReadOnlyList<BindingDto> bindings,
        bool isCaptureActive = false) => new(
        GlobalOperatingModeDto.Enabled,
        SelectedDeviceId: deviceId,
        IsCaptureActive: isCaptureActive,
        CaptureExpiresAt: isCaptureActive ? DateTimeOffset.UtcNow.AddSeconds(10) : null,
        CapturedKey: null,
        Devices:
        [
            new DeviceDto(
                deviceId,
                "Regression numpad",
                Nickname: null,
                LayoutId: "standalone-numpad",
                VendorId: 0x2516,
                ProductId: 0x017F,
                SerialNumber: null,
                KeyboardType: "Windows keyboard",
                LastSeen: DateTimeOffset.UtcNow,
                IsConnected: true),
        ],
        Bindings: bindings,
        new DiagnosticDto(
            AgentProcessId: 1,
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

    private static async Task WaitUntilAsync(Func<bool> predicate, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 100 && !predicate(); attempt++)
        {
            await Task.Delay(10, cancellationToken);
        }

        Assert.True(predicate());
    }

    private sealed class ScriptedAgentClient(
        Func<AgentRequest, CancellationToken, Task<AgentResponse>> handler) : IAgentClient
    {
        private int requestCount;

        public int RequestCount => Volatile.Read(ref requestCount);

        public Task<AgentResponse> SendAsync(
            AgentRequest request,
            CancellationToken cancellationToken,
            TimeSpan? timeoutOverride = null)
        {
            Interlocked.Increment(ref requestCount);
            return handler(request, cancellationToken);
        }
    }
}
