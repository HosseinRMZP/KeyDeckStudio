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
    public async Task LaunchAsyncExplicitLocalExecutableUsesExactPathWithoutShell()
    {
        var executablePath = Path.Combine(AppContext.BaseDirectory, $"approved-{Guid.NewGuid():N}.exe");
        await File.WriteAllBytesAsync(executablePath, [0], TestContext.Current.CancellationToken);
        try
        {
            var starter = new RecordingProcessStarter();
            var launcher = new ProcessActionLauncher(starter);

            var result = await launcher.LaunchAsync(
                new LaunchApplicationAction(executablePath),
                CancellationToken.None);

            Assert.True(result.IsSuccess);
            var startInfo = Assert.IsType<ProcessStartInfo>(starter.StartInfo);
            Assert.Equal(executablePath, startInfo.FileName);
            Assert.False(startInfo.UseShellExecute);
            Assert.Empty(startInfo.ArgumentList);
        }
        finally
        {
            File.Delete(executablePath);
        }
    }

    [Fact]
    public async Task LaunchAsyncMissingApprovedExecutableIsRejectedWithoutStartingProcess()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);
        var missingPath = Path.Combine(AppContext.BaseDirectory, $"missing-{Guid.NewGuid():N}.exe");

        var result = await launcher.LaunchAsync(
            new LaunchApplicationAction(missingPath),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("application_not_found", result.ErrorCode);
        Assert.Equal(0, starter.CallCount);
    }

    [Fact]
    public async Task LaunchAsyncAbsoluteCommandInterpreterIsRejectedWithoutStartingProcess()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);
        var commandInterpreter = Path.Combine(Environment.SystemDirectory, "cmd.exe");

        var result = await launcher.LaunchAsync(
            new LaunchApplicationAction(commandInterpreter),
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
    public async Task LaunchAsyncApprovedAudioDelegatesToAudioPlayer()
    {
        var audioPath = Path.Combine(AppContext.BaseDirectory, $"voice-{Guid.NewGuid():N}.wav");
        await File.WriteAllBytesAsync(audioPath, [0], TestContext.Current.CancellationToken);
        try
        {
            var starter = new RecordingProcessStarter();
            var audioPlayer = new RecordingAudioPlayer();
            var launcher = new ProcessActionLauncher(starter, audioPlayer);

            var result = await launcher.LaunchAsync(new PlayAudioAction(audioPath), CancellationToken.None);

            Assert.True(result.IsSuccess);
            Assert.Equal(audioPath, audioPlayer.LastFilePath);
            Assert.Equal(0, starter.CallCount);
        }
        finally
        {
            File.Delete(audioPath);
        }
    }

    [Fact]
    public async Task LaunchAsyncApprovedTextDelegatesToTextInjector()
    {
        const string text = "سلام، این متن با کیبورد اضافی نوشته شد.";
        var starter = new RecordingProcessStarter();
        var audioPlayer = new RecordingAudioPlayer();
        var textInjector = new RecordingTextInjector();
        var launcher = new ProcessActionLauncher(starter, audioPlayer, textInjector);

        var result = await launcher.LaunchAsync(
            new InsertTextAction(text, eraseTriggerCharacter: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(text, textInjector.LastText);
        Assert.True(textInjector.ErasePreviousCharacter);
        Assert.Equal(0, starter.CallCount);
        Assert.Null(audioPlayer.LastFilePath);
    }

    [Fact]
    public async Task LaunchAsyncApprovedWebsiteUsesDefaultBrowserAssociation()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);

        var result = await launcher.LaunchAsync(
            new OpenWebsiteAction("https://example.com/path"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var startInfo = Assert.IsType<ProcessStartInfo>(starter.StartInfo);
        Assert.Equal("https://example.com/path", startInfo.FileName);
        Assert.True(startInfo.UseShellExecute);
        Assert.Empty(startInfo.ArgumentList);
    }

    [Fact]
    public async Task LaunchAsyncSequenceExecutesReviewedStepsInOrder()
    {
        var audioPath = Path.Combine(AppContext.BaseDirectory, $"sequence-{Guid.NewGuid():N}.wav");
        await File.WriteAllBytesAsync(audioPath, [0], TestContext.Current.CancellationToken);
        try
        {
            var starter = new RecordingProcessStarter();
            var audioPlayer = new RecordingAudioPlayer();
            var textInjector = new RecordingTextInjector();
            var launcher = new ProcessActionLauncher(starter, audioPlayer, textInjector);
            var sequence = new SequenceAction(
                [LaunchApplicationAction.CreateNotepad(), new PlayAudioAction(audioPath)]);

            var result = await launcher.LaunchAsync(sequence, CancellationToken.None);

            Assert.True(result.IsSuccess);
            Assert.Equal(1, starter.CallCount);
            Assert.Equal(audioPath, audioPlayer.LastFilePath);
        }
        finally
        {
            File.Delete(audioPath);
        }
    }

    [Fact]
    public async Task LaunchAsyncSequenceStopsAfterFirstFailure()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);
        var sequence = new SequenceAction(
            [new LaunchApplicationAction("powershell.exe"), LaunchApplicationAction.CreateNotepad()]);

        var result = await launcher.LaunchAsync(sequence, CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("sequence_step_failed", result.ErrorCode);
        Assert.Equal(0, starter.CallCount);
    }

    [Fact]
    public async Task LaunchAsyncSequenceDelayIsCancellableBeforeNextStep()
    {
        var starter = new RecordingProcessStarter();
        var launcher = new ProcessActionLauncher(starter);
        var sequence = new SequenceAction(
            [new DelayAction(10_000), LaunchApplicationAction.CreateNotepad()]);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var result = await launcher.LaunchAsync(sequence, cancellation.Token);

        Assert.Equal(ActionExecutionStatus.Canceled, result.Status);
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

    private sealed class RecordingAudioPlayer : IAudioPlayer
    {
        internal string? LastFilePath { get; private set; }

        public Task<bool> PlayAsync(string filePath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastFilePath = filePath;
            return Task.FromResult(true);
        }
    }

    private sealed class RecordingTextInjector : ITextInjector
    {
        internal string? LastText { get; private set; }

        internal bool ErasePreviousCharacter { get; private set; }

        public bool Insert(string text, bool erasePreviousCharacter)
        {
            LastText = text;
            ErasePreviousCharacter = erasePreviousCharacter;
            return true;
        }
    }
}
