using System.Diagnostics;
using KeyDeckStudio.Application.AutomationPlans;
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
    public async Task LaunchAsyncVideoFailsClosedWhileFeatureGateIsDisabled()
    {
        var videoPath = Path.Combine(AppContext.BaseDirectory, $"disabled-{Guid.NewGuid():N}.mp4");
        await File.WriteAllBytesAsync(videoPath, [0], TestContext.Current.CancellationToken);
        try
        {
            var videoPlayer = new RecordingVideoPlayer();
            var resolver = new RecordingResourceResolver(videoPath);
            var launcher = new ProcessActionLauncher(
                new RecordingProcessStarter(),
                new RecordingAudioPlayer(),
                new RecordingTextInjector(),
                videoPlayer,
                resolver,
                localMediaPlaybackEnabled: false);

            var result = await launcher.LaunchAsync(
                new PlayVideoAction("vid_11111111111111111111111111111111"),
                CancellationToken.None);

            Assert.Equal(ActionExecutionStatus.Failed, result.Status);
            Assert.Equal("local_media_playback_disabled", result.ErrorCode);
            Assert.Equal(0, videoPlayer.CallCount);
            Assert.Equal(0, resolver.CallCount);
        }
        finally
        {
            File.Delete(videoPath);
        }
    }

    [Fact]
    public async Task EnabledVideoWaitsForPlaybackCompletion()
    {
        var videoPath = Path.Combine(AppContext.BaseDirectory, $"enabled-{Guid.NewGuid():N}.mp4");
        await File.WriteAllBytesAsync(videoPath, [0], TestContext.Current.CancellationToken);
        try
        {
            var videoPlayer = new RecordingVideoPlayer { WaitForCompletion = true };
            var resolver = new RecordingResourceResolver(videoPath);
            var launcher = new ProcessActionLauncher(
                new RecordingProcessStarter(),
                new RecordingAudioPlayer(),
                new RecordingTextInjector(),
                videoPlayer,
                resolver,
                localMediaPlaybackEnabled: true);

            var pending = launcher.LaunchAsync(
                new PlayVideoAction("vid_22222222222222222222222222222222"),
                CancellationToken.None);
            await videoPlayer.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(pending.IsCompleted);
            videoPlayer.Complete(VideoPlaybackOutcome.Completed);
            var result = await pending;

            Assert.True(result.IsSuccess);
            Assert.Equal(videoPath, videoPlayer.LastFilePath);
        }
        finally
        {
            File.Delete(videoPath);
        }
    }

    [Fact]
    public async Task ControlledAudioFailsClosedBeforeResolutionWhileFeatureIsDisabled()
    {
        var audioPlayer = new RecordingAudioPlayer();
        var resolver = new RecordingResourceResolver(@"C:\controlled\voice.wav");
        var launcher = new ProcessActionLauncher(
            new RecordingProcessStarter(),
            audioPlayer,
            new RecordingTextInjector(),
            new RecordingVideoPlayer(),
            resolver,
            localMediaPlaybackEnabled: false);

        var result = await launcher.LaunchAsync(
            new PlayControlledAudioAction("aud_11111111111111111111111111111111"),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("local_media_playback_disabled", result.ErrorCode);
        Assert.Equal(0, resolver.CallCount);
        Assert.Null(audioPlayer.LastFilePath);
    }

    [Fact]
    public async Task ControlledAudioResolvesExactAudioReferenceBeforePlayback()
    {
        var audioPath = Path.Combine(
            AppContext.BaseDirectory,
            $"controlled-{Guid.NewGuid():N}.wav");
        await File.WriteAllBytesAsync(audioPath, [0], TestContext.Current.CancellationToken);
        try
        {
            var audioPlayer = new RecordingAudioPlayer();
            var resolver = new RecordingResourceResolver(audioPath);
            var launcher = new ProcessActionLauncher(
                new RecordingProcessStarter(),
                audioPlayer,
                new RecordingTextInjector(),
                new RecordingVideoPlayer(),
                resolver,
                localMediaPlaybackEnabled: true);

            var result = await launcher.LaunchAsync(
                new PlayControlledAudioAction("aud_22222222222222222222222222222222"),
                CancellationToken.None);

            Assert.True(result.IsSuccess);
            Assert.Equal(1, resolver.CallCount);
            Assert.Equal(audioPath, audioPlayer.LastFilePath);
        }
        finally
        {
            File.Delete(audioPath);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("vid_11111111111111111111111111111111")]
    [InlineData("aud_not-opaque")]
    public void ControlledAudioRejectsInvalidOrMismatchedReference(string referenceId)
    {
        Assert.Throws<ArgumentException>(() => new PlayControlledAudioAction(referenceId));
    }

    [Fact]
    public async Task VideoCancellationStopsSequenceBeforeNextStep()
    {
        var videoPath = Path.Combine(AppContext.BaseDirectory, $"sequence-{Guid.NewGuid():N}.webm");
        await File.WriteAllBytesAsync(videoPath, [0], TestContext.Current.CancellationToken);
        try
        {
            var starter = new RecordingProcessStarter();
            var videoPlayer = new RecordingVideoPlayer { Outcome = VideoPlaybackOutcome.Canceled };
            var resolver = new RecordingResourceResolver(videoPath);
            var launcher = new ProcessActionLauncher(
                starter,
                new RecordingAudioPlayer(),
                new RecordingTextInjector(),
                videoPlayer,
                resolver,
                localMediaPlaybackEnabled: true);
            var sequence = new SequenceAction(
                [new PlayVideoAction("vid_33333333333333333333333333333333"), LaunchApplicationAction.CreateNotepad()]);

            var result = await launcher.LaunchAsync(sequence, CancellationToken.None);

            Assert.Equal(ActionExecutionStatus.Canceled, result.Status);
            Assert.Equal(0, starter.CallCount);
        }
        finally
        {
            File.Delete(videoPath);
        }
    }

    [Fact]
    public async Task EnabledVideoRejectsUnapprovedPathWithoutCallingPlayer()
    {
        var videoPlayer = new RecordingVideoPlayer();
        var resolver = new RecordingResourceResolver(@"C:\media\clip.mkv");
        var launcher = new ProcessActionLauncher(
            new RecordingProcessStarter(),
            new RecordingAudioPlayer(),
            new RecordingTextInjector(),
            videoPlayer,
            resolver,
            localMediaPlaybackEnabled: true);

        var result = await launcher.LaunchAsync(
            new PlayVideoAction("vid_44444444444444444444444444444444"),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("video_file_not_approved", result.ErrorCode);
        Assert.Equal(0, videoPlayer.CallCount);
    }

    [Fact]
    public async Task MediaWaitFailsClosedWhileFeatureGateIsDisabled()
    {
        var audioPlayer = new RecordingAudioPlayer();
        var launcher = new ProcessActionLauncher(
            new RecordingProcessStarter(),
            audioPlayer,
            new RecordingTextInjector(),
            new RecordingVideoPlayer(),
            new RecordingResourceResolver(@"C:\controlled\video.mp4"),
            localMediaPlaybackEnabled: false);

        var result = await launcher.LaunchAsync(
            new WaitForMediaCompletionAction(1_000),
            CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.Failed, result.Status);
        Assert.Equal("local_media_playback_disabled", result.ErrorCode);
        Assert.Equal(0, audioPlayer.WaitCallCount);
    }

    [Fact]
    public async Task CompletedAudioWaitAllowsSequenceToAdvance()
    {
        var starter = new RecordingProcessStarter();
        var audioPlayer = new RecordingAudioPlayer
        {
            CompletionOutcome = AudioPlaybackOutcome.Completed,
        };
        var launcher = new ProcessActionLauncher(
            starter,
            audioPlayer,
            new RecordingTextInjector(),
            new RecordingVideoPlayer(),
            new RecordingResourceResolver(@"C:\controlled\video.mp4"),
            localMediaPlaybackEnabled: true);
        var sequence = new SequenceAction(
            [new WaitForMediaCompletionAction(1_000), LaunchApplicationAction.CreateNotepad()]);

        var result = await launcher.LaunchAsync(sequence, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, audioPlayer.WaitCallCount);
        Assert.Equal(1, starter.CallCount);
    }

    [Fact]
    public async Task TimedOutAudioWaitStopsPlaybackAndSequence()
    {
        var starter = new RecordingProcessStarter();
        var audioPlayer = new RecordingAudioPlayer { WaitIndefinitely = true };
        var launcher = new ProcessActionLauncher(
            starter,
            audioPlayer,
            new RecordingTextInjector(),
            new RecordingVideoPlayer(),
            new RecordingResourceResolver(@"C:\controlled\video.mp4"),
            localMediaPlaybackEnabled: true);
        var sequence = new SequenceAction(
            [new WaitForMediaCompletionAction(100), LaunchApplicationAction.CreateNotepad()]);

        var result = await launcher.LaunchAsync(sequence, CancellationToken.None);

        Assert.Equal(ActionExecutionStatus.TimedOut, result.Status);
        Assert.Equal(1, audioPlayer.StopCallCount);
        Assert.Equal(0, starter.CallCount);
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

    [Theory]
    [InlineData(0, ActionExecutionStatus.Succeeded)]
    [InlineData(2, ActionExecutionStatus.TimedOut)]
    [InlineData(3, ActionExecutionStatus.Failed)]
    public async Task TargetBoundNotepadTextDelegatesToDedicatedAutomation(
        int outcomeValue,
        ActionExecutionStatus expectedStatus)
    {
        var automation = new RecordingNotepadTextAutomation
        {
            Outcome = (NotepadTextAutomationOutcome)outcomeValue,
        };
        var launcher = new ProcessActionLauncher(
            new RecordingProcessStarter(),
            new RecordingAudioPlayer(),
            new RecordingTextInjector(),
            new RecordingVideoPlayer(),
            new RecordingResourceResolver(@"C:\controlled\video.mp4"),
            localMediaPlaybackEnabled: false,
            notepadTextAutomation: automation);

        var result = await launcher.LaunchAsync(
            new WriteNotepadTextAction("reviewed target text"),
            CancellationToken.None);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal("reviewed target text", automation.LastText);
        Assert.Equal(TimeSpan.FromSeconds(5), automation.LastTimeout);
    }

    [Fact]
    public async Task TargetBoundNotepadTextPreservesCancellation()
    {
        var automation = new RecordingNotepadTextAutomation();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var launcher = new ProcessActionLauncher(
            new RecordingProcessStarter(),
            new RecordingAudioPlayer(),
            new RecordingTextInjector(),
            new RecordingVideoPlayer(),
            new RecordingResourceResolver(@"C:\controlled\video.mp4"),
            localMediaPlaybackEnabled: false,
            notepadTextAutomation: automation);

        var result = await launcher.LaunchAsync(
            new WriteNotepadTextAction("reviewed target text"),
            cancellation.Token);

        Assert.Equal(ActionExecutionStatus.Canceled, result.Status);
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

        internal AudioPlaybackOutcome CompletionOutcome { get; init; } = AudioPlaybackOutcome.Completed;

        internal bool WaitIndefinitely { get; init; }

        internal int WaitCallCount { get; private set; }

        internal int StopCallCount { get; private set; }

        public Task<bool> PlayAsync(string filePath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastFilePath = filePath;
            return Task.FromResult(true);
        }

        public async Task<AudioPlaybackOutcome> WaitForCompletionAsync(
            CancellationToken cancellationToken)
        {
            WaitCallCount++;
            if (WaitIndefinitely)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            return CompletionOutcome;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StopCallCount++;
            return Task.CompletedTask;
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

    private sealed class RecordingNotepadTextAutomation : INotepadTextAutomation
    {
        internal NotepadTextAutomationOutcome Outcome { get; init; } =
            NotepadTextAutomationOutcome.Succeeded;

        internal string? LastText { get; private set; }

        internal TimeSpan LastTimeout { get; private set; }

        public Task<NotepadTextAutomationOutcome> WriteAsync(
            string text,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            LastText = text;
            LastTimeout = timeout;
            return Task.FromResult(cancellationToken.IsCancellationRequested
                ? NotepadTextAutomationOutcome.Canceled
                : Outcome);
        }
    }

    private sealed class RecordingVideoPlayer : IVideoPlayer
    {
        private readonly TaskCompletionSource<VideoPlaybackOutcome> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal int CallCount { get; private set; }

        internal string? LastFilePath { get; private set; }

        internal VideoPlaybackOutcome Outcome { get; init; } = VideoPlaybackOutcome.Completed;

        internal bool WaitForCompletion { get; init; }

        internal TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<VideoPlaybackOutcome> PlayToCompletionAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            LastFilePath = filePath;
            Started.TrySetResult();
            return WaitForCompletion ? completion.Task : Task.FromResult(Outcome);
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            completion.TrySetResult(VideoPlaybackOutcome.Canceled);
            return Task.CompletedTask;
        }

        internal void Complete(VideoPlaybackOutcome outcome) => completion.TrySetResult(outcome);
    }

    private sealed class RecordingResourceResolver(string localPath) : IAutomationResourceResolver
    {
        internal int CallCount { get; private set; }

        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Resolved,
                expectedKind,
                localPath));
        }
    }
}
