using System.Diagnostics;
using System.IO;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;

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

    /// <summary>Initializes a launcher backed by <see cref="Process.Start(ProcessStartInfo)"/>.</summary>
    public ProcessActionLauncher()
        : this(SystemProcessStarter.Instance, new WpfAudioPlayer(), new SendInputTextInjector())
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter)
        : this(processStarter, new WpfAudioPlayer(), new SendInputTextInjector())
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter, IAudioPlayer audioPlayer)
        : this(processStarter, audioPlayer, new SendInputTextInjector())
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter, IAudioPlayer audioPlayer, ITextInjector textInjector)
    {
        ArgumentNullException.ThrowIfNull(processStarter);
        ArgumentNullException.ThrowIfNull(audioPlayer);
        ArgumentNullException.ThrowIfNull(textInjector);
        _processStarter = processStarter;
        _audioPlayer = audioPlayer;
        _textInjector = textInjector;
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
            InsertTextAction textAction => Task.FromResult(InsertText(textAction, cancellationToken)),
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

}
