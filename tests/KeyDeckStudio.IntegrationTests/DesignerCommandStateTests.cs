using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;

namespace KeyDeckStudio.IntegrationTests;

public sealed class DesignerCommandStateTests
{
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
        Assert.False(viewModel.DeleteVisualBindingCommand.CanExecute(null));
        Assert.False(viewModel.SaveSequenceCommand.CanExecute(null));
        Assert.False(viewModel.ClearSequenceCommand.CanExecute(null));

        viewModel.SetAgentAvailability(isAvailable: true);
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
}
