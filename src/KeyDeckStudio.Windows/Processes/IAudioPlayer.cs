namespace KeyDeckStudio.Windows.Processes;

internal interface IAudioPlayer
{
    Task<bool> PlayAsync(string filePath, CancellationToken cancellationToken);

    Task<AudioPlaybackOutcome> WaitForCompletionAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}

internal enum AudioPlaybackOutcome
{
    Completed = 0,
    Failed = 1,
    Canceled = 2,
    NoActiveSession = 3,
}
