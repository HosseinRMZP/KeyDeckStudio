using System.Diagnostics;
using System.IO;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Windows.Processes;

/// <summary>
/// Starts the allowlisted Phase 1 application directly in the interactive user session.
/// </summary>
public sealed class ProcessActionLauncher : IActionLauncher
{
    private const string PhaseOneExecutable = "notepad.exe";
    private readonly IProcessStarter _processStarter;

    /// <summary>Initializes a launcher backed by <see cref="Process.Start(ProcessStartInfo)"/>.</summary>
    public ProcessActionLauncher()
        : this(SystemProcessStarter.Instance)
    {
    }

    internal ProcessActionLauncher(IProcessStarter processStarter)
    {
        ArgumentNullException.ThrowIfNull(processStarter);
        _processStarter = processStarter;
    }

    /// <inheritdoc />
    public Task<ActionExecutionResult> LaunchAsync(
        LaunchApplicationAction action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ActionExecutionResult.Canceled());
        }

        if (!string.Equals(action.ExecutablePath, PhaseOneExecutable, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "application_not_allowlisted",
                "Only the Phase 1 Notepad action is enabled."));
        }

        if (action.Arguments.Count != 0)
        {
            return Task.FromResult(ActionExecutionResult.Failure(
                "application_arguments_not_allowed",
                "The Phase 1 Notepad action does not accept arguments."));
        }

        var startInfo = new ProcessStartInfo
        {
            // Resolve the allowlisted executable explicitly so CreateProcess cannot
            // select a same-named binary from the current directory or PATH.
            FileName = Path.Combine(Environment.SystemDirectory, PhaseOneExecutable),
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
}
