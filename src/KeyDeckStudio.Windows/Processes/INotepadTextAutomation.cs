namespace KeyDeckStudio.Windows.Processes;

internal enum NotepadTextAutomationOutcome
{
    Succeeded,
    Canceled,
    TimedOut,
    Failed,
}

internal interface INotepadTextAutomation
{
    Task<NotepadTextAutomationOutcome> WriteAsync(
        string text,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}
