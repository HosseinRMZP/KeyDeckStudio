using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace KeyDeckStudio.Windows.Processes;

/// <summary>
/// Uses Windows UI Automation to write only to an editable control owned by
/// the exact built-in Notepad process started by this operation.
/// </summary>
internal sealed class WindowsNotepadTextAutomation : INotepadTextAutomation
{
    private const string NotepadExecutable = "notepad.exe";
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    internal static WindowsNotepadTextAutomation Instance { get; } = new();

    private WindowsNotepadTextAutomation()
    {
    }

    public async Task<NotepadTextAutomationOutcome> WriteAsync(
        string text,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        if (cancellationToken.IsCancellationRequested)
        {
            return NotepadTextAutomationOutcome.Canceled;
        }

        Process? process = null;
        try
        {
            process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, NotepadExecutable),
                UseShellExecute = false,
            });
            if (process is null)
            {
                return NotepadTextAutomationOutcome.Failed;
            }

            var operation = Task.Run(
                () => WriteCore(process, text, timeout, cancellationToken),
                CancellationToken.None);
            try
            {
                var outcome = await operation
                    .WaitAsync(timeout + TimeSpan.FromMilliseconds(250), cancellationToken)
                    .ConfigureAwait(false);
                if (outcome != NotepadTextAutomationOutcome.Succeeded)
                {
                    TryTerminateOwnedProcess(process);
                }

                process.Dispose();
                return outcome;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                TryTerminateOwnedProcess(process);
                DisposeAfterCompletion(operation, process);
                return NotepadTextAutomationOutcome.Canceled;
            }
            catch (TimeoutException)
            {
                TryTerminateOwnedProcess(process);
                DisposeAfterCompletion(operation, process);
                return NotepadTextAutomationOutcome.TimedOut;
            }
        }
        catch (Exception exception) when (exception is
            Win32Exception or
            InvalidOperationException or
            UnauthorizedAccessException)
        {
            process?.Dispose();
            return NotepadTextAutomationOutcome.Failed;
        }
    }

    private static NotepadTextAutomationOutcome WriteCore(
        Process process,
        string text,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return NotepadTextAutomationOutcome.Canceled;
        }

        try
        {
            var deadline = Stopwatch.StartNew();
            while (deadline.Elapsed < timeout)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return NotepadTextAutomationOutcome.Canceled;
                }

                process.Refresh();
                if (process.HasExited)
                {
                    return NotepadTextAutomationOutcome.Failed;
                }

                if (process.MainWindowHandle != IntPtr.Zero &&
                    TryWriteToOwnedEditableControl(process.MainWindowHandle, process.Id, text))
                {
                    return NotepadTextAutomationOutcome.Succeeded;
                }

                Thread.Sleep(PollInterval);
            }

            return NotepadTextAutomationOutcome.TimedOut;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return NotepadTextAutomationOutcome.Canceled;
        }
        catch (Exception exception) when (exception is
            Win32Exception or
            InvalidOperationException or
            UnauthorizedAccessException or
            COMException or
            ElementNotAvailableException)
        {
            return NotepadTextAutomationOutcome.Failed;
        }
    }

    private static void TryTerminateOwnedProcess(Process process)
    {
        try
        {
            process.Refresh();
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: false);
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            // Failure remains closed; this process was created and is owned by this operation.
        }
    }

    private static void DisposeAfterCompletion(
        Task<NotepadTextAutomationOutcome> operation,
        Process process)
    {
        _ = operation.ContinueWith(
            static (completed, state) =>
            {
                _ = completed.Exception;
                ((Process)state!).Dispose();
            },
            process,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private static bool TryWriteToOwnedEditableControl(
        IntPtr windowHandle,
        int processId,
        string text)
    {
        var window = AutomationElement.FromHandle(windowHandle);
        if (window.Current.ProcessId != processId)
        {
            return false;
        }

        var editableTypes = new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
        var candidates = window.FindAll(TreeScope.Descendants, editableTypes);
        foreach (AutomationElement candidate in candidates)
        {
            if (candidate.Current.ProcessId != processId ||
                !candidate.TryGetCurrentPattern(ValuePattern.Pattern, out var rawPattern))
            {
                continue;
            }

            var valuePattern = (ValuePattern)rawPattern;
            if (valuePattern.Current.IsReadOnly)
            {
                continue;
            }

            valuePattern.SetValue(text);
            return true;
        }

        return false;
    }
}
