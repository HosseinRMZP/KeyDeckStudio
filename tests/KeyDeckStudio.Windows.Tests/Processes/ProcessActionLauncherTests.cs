using System.Diagnostics;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Windows.Processes;

namespace KeyDeckStudio.Windows.Tests.Processes;

public sealed class ProcessActionLauncherTests
{
    [Fact]
    public async Task LaunchAsyncUsesTrustedAbsoluteExecutableWithoutShell()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);
        var action = new LaunchApplicationAction("NoTePaD.ExE");

        var result = await launcher.LaunchAsync(action, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, starter.CallCount);
        var startInfo = Assert.IsType<ProcessStartInfo>(starter.StartInfo);
        Assert.Equal(
            Path.Combine(Environment.SystemDirectory, "notepad.exe"),
            startInfo.FileName);
        Assert.False(startInfo.UseShellExecute);
        Assert.Empty(startInfo.ArgumentList);
    }

    [Fact]
    public async Task LaunchAsyncCanceledBeforeLaunchDoesNotStartProcess()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await launcher.LaunchAsync(LaunchApplicationAction.CreateNotepad(), cancellation.Token);

        Assert.Equal(ActionExecutionStatus.Canceled, result.Status);
        Assert.Equal(0, starter.CallCount);
    }

    [Fact]
    public async Task LaunchAsyncNonAllowlistedExecutableIsRejectedWithoutStartingProcess()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);

        var result = await launcher.LaunchAsync(
            new LaunchApplicationAction("powershell.exe"),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("application_not_allowlisted", result.ErrorCode);
        Assert.Equal(0, starter.CallCount);
    }

    [Fact]
    public async Task LaunchAsyncNotepadArgumentsAreRejectedWithoutStartingProcess()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);

        var result = await launcher.LaunchAsync(
            new LaunchApplicationAction("notepad.exe", ["/p", "document.txt"]),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("application_arguments_not_allowed", result.ErrorCode);
        Assert.Equal(0, starter.CallCount);
    }

    [Fact]
    public async Task LaunchAsyncStartFailureReturnsRedactedResult()
    {
        const string sensitiveExceptionText = "C:\\Users\\Person\\private.txt";
        var starter = new RecordingProcessStarter
        {
            ExceptionToThrow = new System.ComponentModel.Win32Exception(sensitiveExceptionText),
        };
        var launcher = new ProcessActionLauncher(starter);

        var result = await launcher.LaunchAsync(
            LaunchApplicationAction.CreateNotepad(),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("process_start_failed", result.ErrorCode);
        Assert.False(result.Message.Contains(sensitiveExceptionText, StringComparison.Ordinal));
    }

    private sealed class RecordingProcessStarter : IProcessStarter
    {
        internal int CallCount { get; private set; }

        internal Exception? ExceptionToThrow { get; init; }

        internal ProcessStartInfo? StartInfo { get; private set; }

        public bool Start(ProcessStartInfo startInfo)
        {
            CallCount++;
            StartInfo = startInfo;
            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            return true;
        }
    }
}
