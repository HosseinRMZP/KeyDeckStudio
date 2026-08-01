using System.Diagnostics;
using System.IO;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Windows.Processes;

/// <summary>
/// Executes reviewed local actions in the interactive user session.
/// </summary>
public sealed class ProcessActionLauncher : IActionLauncher
{
    private const string PhaseOneExecutable = "notepad.exe";
    private readonly IProcessStarter _processStarter;
    private readonly IAudioPlayer _audioPlayer;
    private readonly ITextInjector _textInjector;
    private readonly IVideoPlayer _videoPlayer;
    private readonly IAutomationResourceResolver _automationResourceResolver;
    private readonly INotepadTextAutomation _notepadTextAutomation;
    private readonly bool _localMediaPlaybackEnabled;

    /// <summary>Initializes a launcher backed by <see cref="Process.Start(ProcessStartInfo)"/>.</summary>
    public ProcessActionLauncher()
        : this(
            SystemProcessStarter.Instance,
            new WpfAudioPlayer(),
            new SendInputTextInjector(),
            new WpfVideoPlayer(),
            RejectingAutomationResourceResolver.Instance,
            FutureFeatureDefaults.Values[FutureProductFeature.LocalMediaPlayback],
            WindowsNotepadTextAutomation.Instance)
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter)
        : this(processStarter, new WpfAudioPlayer(), new SendInputTextInjector(), new WpfVideoPlayer(), RejectingAutomationResourceResolver.Instance, false)
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter, IAudioPlayer audioPlayer)
        : this(processStarter, audioPlayer, new SendInputTextInjector(), new WpfVideoPlayer(), RejectingAutomationResourceResolver.Instance, false)
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter, IAudioPlayer audioPlayer, ITextInjector textInjector)
        : this(processStarter, audioPlayer, textInjector, new WpfVideoPlayer(), RejectingAutomationResourceResolver.Instance, false)
    {
    }

    internal ProcessActionLauncher(
        IProcessStarter processStarter,
        IAudioPlayer audioPlayer,
        ITextInjector textInjector,
        IVideoPlayer videoPlayer,
        IAutomationResourceResolver automationResourceResolver,
        bool localMediaPlaybackEnabled,
        INotepadTextAutomation? notepadTextAutomation = null)
    {
        ArgumentNullException.ThrowIfNull(processStarter);
        ArgumentNullException.ThrowIfNull(audioPlayer);
        ArgumentNullException.ThrowIfNull(textInjector);
        ArgumentNullException.ThrowIfNull(videoPlayer);
        ArgumentNullException.ThrowIfNull(automationResourceResolver);
        _processStarter = processStarter;
        _audioPlayer = audioPlayer;
        _textInjector = textInjector;
        _videoPlayer = videoPlayer;
        _automationResourceResolver = automationResourceResolver;
        _localMediaPlaybackEnabled = localMediaPlaybackEnabled;
        _notepadTextAutomation = notepadTextAutomation ?? RejectingNotepadTextAutomation.Instance;
    }

    /// <inheritdoc />
    public Task<ActionExecutionResult> LaunchAsync(
        BindingAction action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        return action switch
        {
            LaunchApplicationAction applicationAction =>
                LaunchApplicationAsync(applicationAction, cancellationToken),
            PlayAudioAction audioAction => PlayAudioAsync(audioAction, cancellationToken),
            PlayControlledAudioAction controlledAudioAction =>
                PlayControlledAudioAsync(controlledAudioAction, cancellationToken),
            PlayVideoAction videoAction => PlayVideoAsync(videoAction, cancellationToken),
            WaitForMediaCompletionAction waitAction =>
                WaitForMediaCompletionAsync(waitAction, cancellationToken),
            InsertTextAction textAction => Task.FromResult(InsertText(textAction, cancellationToken)),
            WriteNotepadTextAction notepadTextAction =>
                WriteNotepadTextAsync(notepadTextAction, cancellationToken),
            OpenWebsiteAction websiteAction => OpenWebsiteAsync(websiteAction, cancellationToken),
            DelayAction delayAction => DelayAsync(delayAction, cancellationToken),
            SequenceAction sequenceAction => ExecuteSequenceAsync(sequenceAction, cancellationToken),
            _ => Task.FromResult(ActionExecutionResult.Failure(
                "action_not_supported",
                "The assigned action is not supported.")),
        };
    }

    private Task<ActionExecutionResult> LaunchApplicationAsync(
        LaunchApplicationAction action,
        CancellationToken cancellationToken)
    {

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ActionExecutionResult.Canceled());
        }

        if (action.Arguments.Count != 0)
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "application_arguments_not_allowed",
                "Assigned applications do not accept arguments."));
        }

        string executablePath;
        if (string.Equals(action.ExecutablePath, PhaseOneExecutable, StringComparison.OrdinalIgnoreCase))
        {
            // Resolve the built-in executable explicitly so CreateProcess cannot
            // select a same-named binary from the current directory or PATH.
            executablePath = Path.Combine(Environment.SystemDirectory, PhaseOneExecutable);
        }
        else if (ApprovedExecutablePolicy.TryNormalize(action.ExecutablePath, out var approvedPath))
        {
            executablePath = approvedPath;
            if (!File.Exists(executablePath))
            {
                return Task.FromResult(ActionExecutionResult.Failure(
                    "application_not_found",
                    "The assigned application no longer exists."));
            }
        }
        else
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "application_not_allowlisted",
                "The assigned application path is not permitted."));
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
        };
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ActionExecutionResult.Canceled());
        }

        try
        {
            return Task.FromResult(
                _processStarter.Start(startInfo)
                    ? ActionExecutionResult.Success("Application started.")
                    : ActionExecutionResult.Failure("process_start_returned_null", "Windows did not start the application."));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "process_start_failed",
                "Windows could not start the application."));
        }
        catch (InvalidOperationException)
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "process_start_failed",
                "Windows could not start the application."));
        }
    }

    private async Task<ActionExecutionResult> PlayAudioAsync(
        PlayAudioAction action,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled();
        }

        if (!ApprovedAudioFilePolicy.TryNormalize(action.FilePath, out var audioPath))
        {
            return ActionExecutionResult.Failure(
                "audio_file_not_approved",
                "The assigned audio path is not permitted.");
        }

        if (!File.Exists(audioPath))
        {
            return ActionExecutionResult.Failure(
                "audio_file_not_found",
                "The assigned audio file no longer exists.");
        }

        try
        {
            return await _audioPlayer.PlayAsync(audioPath, cancellationToken)
                ? ActionExecutionResult.Success("Audio playback started.")
                : ActionExecutionResult.Failure("audio_playback_failed", "Windows could not play the audio file.");
        }
        catch (InvalidOperationException)
        {
            return ActionExecutionResult.Failure("audio_playback_failed", "Windows could not play the audio file.");
        }
    }

    private async Task<ActionExecutionResult> PlayVideoAsync(
        PlayVideoAction action,
        CancellationToken cancellationToken)
    {
        if (!_localMediaPlaybackEnabled)
        {
            return ActionExecutionResult.Failure(
                "local_media_playback_disabled",
                "Local video playback is not enabled.");
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled();
        }

        AutomationResourceResolution resolution;
        try
        {
            resolution = await _automationResourceResolver.ResolveAsync(
                action.MediaReferenceId,
                AutomationResourceKind.Video,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled("Video playback canceled.");
        }

        if (resolution.Status != AutomationResourceResolutionStatus.Resolved ||
            resolution.Kind != AutomationResourceKind.Video ||
            !ApprovedVideoFilePolicy.TryNormalize(resolution.LocalPath, out var videoPath))
        {
            return ActionExecutionResult.Failure(
                "video_file_not_approved",
                "The assigned video path is not permitted.");
        }

        if (!File.Exists(videoPath))
        {
            return ActionExecutionResult.Failure(
                "video_file_not_found",
                "The assigned video file no longer exists.");
        }

        try
        {
            var outcome = await _videoPlayer.PlayToCompletionAsync(videoPath, cancellationToken)
                .ConfigureAwait(false);
            return outcome switch
            {
                VideoPlaybackOutcome.Completed =>
                    ActionExecutionResult.Success("Video playback completed."),
                VideoPlaybackOutcome.Canceled =>
                    ActionExecutionResult.Canceled("Video playback canceled."),
                _ => ActionExecutionResult.Failure(
                    "video_playback_failed",
                    "Windows could not play the video file."),
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await _videoPlayer.StopAsync(CancellationToken.None).ConfigureAwait(false);
            return ActionExecutionResult.Canceled("Video playback canceled.");
        }
        catch (InvalidOperationException)
        {
            return ActionExecutionResult.Failure(
                "video_playback_failed",
                "Windows could not play the video file.");
        }
    }

    private async Task<ActionExecutionResult> PlayControlledAudioAsync(
        PlayControlledAudioAction action,
        CancellationToken cancellationToken)
    {
        if (!_localMediaPlaybackEnabled)
        {
            return ActionExecutionResult.Failure(
                "local_media_playback_disabled",
                "Controlled local audio playback is not enabled.");
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled();
        }

        AutomationResourceResolution resolution;
        try
        {
            resolution = await _automationResourceResolver.ResolveAsync(
                action.MediaReferenceId,
                AutomationResourceKind.Audio,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled("Audio playback canceled.");
        }

        if (resolution.Status != AutomationResourceResolutionStatus.Resolved ||
            resolution.Kind != AutomationResourceKind.Audio ||
            !ApprovedAudioFilePolicy.TryNormalize(resolution.LocalPath, out var audioPath))
        {
            return ActionExecutionResult.Failure(
                "audio_file_not_approved",
                "The controlled audio asset is not permitted.");
        }

        if (!File.Exists(audioPath))
        {
            return ActionExecutionResult.Failure(
                "audio_file_not_found",
                "The controlled audio asset no longer exists.");
        }

        try
        {
            return await _audioPlayer.PlayAsync(audioPath, cancellationToken)
                ? ActionExecutionResult.Success("Controlled audio playback started.")
                : ActionExecutionResult.Failure(
                    "audio_playback_failed",
                    "Windows could not play the controlled audio asset.");
        }
        catch (InvalidOperationException)
        {
            return ActionExecutionResult.Failure(
                "audio_playback_failed",
                "Windows could not play the controlled audio asset.");
        }
    }

    private async Task<ActionExecutionResult> WaitForMediaCompletionAsync(
        WaitForMediaCompletionAction action,
        CancellationToken cancellationToken)
    {
        if (!_localMediaPlaybackEnabled)
        {
            return ActionExecutionResult.Failure(
                "local_media_playback_disabled",
                "Waiting for local media is not enabled.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(action.TimeoutMilliseconds);
        try
        {
            var outcome = await _audioPlayer.WaitForCompletionAsync(timeout.Token)
                .ConfigureAwait(false);
            return outcome switch
            {
                AudioPlaybackOutcome.Completed =>
                    ActionExecutionResult.Success("Media playback completed."),
                AudioPlaybackOutcome.NoActiveSession =>
                    ActionExecutionResult.Failure(
                        "media_session_not_found",
                        "No active media session is available."),
                AudioPlaybackOutcome.Canceled =>
                    ActionExecutionResult.Failure(
                        "media_session_canceled",
                        "The active media session was canceled."),
                _ => ActionExecutionResult.Failure(
                    "media_playback_failed",
                    "The active media session failed."),
            };
        }
        catch (OperationCanceledException)
        {
            await _audioPlayer.StopAsync(CancellationToken.None).ConfigureAwait(false);
            return cancellationToken.IsCancellationRequested
                ? ActionExecutionResult.Canceled("Media completion wait canceled.")
                : ActionExecutionResult.TimedOut("Media completion wait timed out.");
        }
        catch (InvalidOperationException)
        {
            return ActionExecutionResult.Failure(
                "media_playback_failed",
                "The active media session failed.");
        }
    }

    private sealed class RejectingAutomationResourceResolver : IAutomationResourceResolver
    {
        internal static RejectingAutomationResourceResolver Instance { get; } = new();

        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new AutomationResourceResolution(
                AutomationResourceResolutionStatus.NotFound,
                expectedKind));
        }
    }

    private Task<ActionExecutionResult> OpenWebsiteAsync(
        OpenWebsiteAction action,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ActionExecutionResult.Canceled());
        }

        if (!ApprovedWebsitePolicy.TryNormalize(action.Url, out var normalizedUrl))
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "website_not_approved",
                "The assigned website address is not permitted."));
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = normalizedUrl,
                UseShellExecute = true,
            };
            return Task.FromResult(
                _processStarter.Start(startInfo)
                    ? ActionExecutionResult.Success("Website opened in the default browser.")
                    : ActionExecutionResult.Failure("website_open_failed", "Windows did not open the website."));
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "website_open_failed",
                "Windows could not open the website."));
        }
    }

    private ActionExecutionResult InsertText(InsertTextAction action, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled();
        }

        return _textInjector.Insert(action.Text, action.EraseTriggerCharacter)
            ? ActionExecutionResult.Success("Approved text inserted.")
            : ActionExecutionResult.Failure("text_insertion_failed", "Windows could not insert the approved text.");
    }

    private async Task<ActionExecutionResult> WriteNotepadTextAsync(
        WriteNotepadTextAction action,
        CancellationToken cancellationToken)
    {
        var outcome = await _notepadTextAutomation.WriteAsync(
            action.Text,
            TimeSpan.FromSeconds(5),
            cancellationToken).ConfigureAwait(false);
        return outcome switch
        {
            NotepadTextAutomationOutcome.Succeeded =>
                ActionExecutionResult.Success("Approved text written to the new Notepad window."),
            NotepadTextAutomationOutcome.Canceled =>
                ActionExecutionResult.Canceled("Notepad text automation canceled."),
            NotepadTextAutomationOutcome.TimedOut =>
                ActionExecutionResult.TimedOut("The new Notepad editor was not ready in time."),
            _ => ActionExecutionResult.Failure(
                "notepad_text_automation_failed",
                "Windows could not write to the new Notepad window."),
        };
    }

    private static async Task<ActionExecutionResult> DelayAsync(
        DelayAction action,
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(action.Milliseconds, cancellationToken).ConfigureAwait(false);
            return ActionExecutionResult.Success("Delay completed.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ActionExecutionResult.Canceled("Delay canceled.");
        }
    }

    private async Task<ActionExecutionResult> ExecuteSequenceAsync(
        SequenceAction sequence,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < sequence.Actions.Count; index++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return ActionExecutionResult.Canceled("The action sequence was canceled.");
            }

            var stepResult = await LaunchAsync(sequence.Actions[index], cancellationToken).ConfigureAwait(false);
            if (stepResult.IsSuccess)
            {
                continue;
            }

            return stepResult.Status switch
            {
                ActionExecutionStatus.Canceled =>
                    ActionExecutionResult.Canceled($"The action sequence was canceled at step {index + 1}."),
                ActionExecutionStatus.TimedOut =>
                    ActionExecutionResult.TimedOut($"The action sequence timed out at step {index + 1}."),
                _ => ActionExecutionResult.Failure(
                    "sequence_step_failed",
                    $"The action sequence stopped at step {index + 1}: {stepResult.Message}"),
            };
        }

        return ActionExecutionResult.Success($"Action sequence completed {sequence.Actions.Count} steps.");
    }

    private sealed class RejectingNotepadTextAutomation : INotepadTextAutomation
    {
        internal static RejectingNotepadTextAutomation Instance { get; } = new();

        public Task<NotepadTextAutomationOutcome> WriteAsync(
            string text,
            TimeSpan timeout,
            CancellationToken cancellationToken) =>
            Task.FromResult(cancellationToken.IsCancellationRequested
                ? NotepadTextAutomationOutcome.Canceled
                : NotepadTextAutomationOutcome.Failed);
    }

}
