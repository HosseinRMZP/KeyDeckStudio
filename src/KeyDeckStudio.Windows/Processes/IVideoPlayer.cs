namespace KeyDeckStudio.Windows.Processes;

internal interface IVideoPlayer
{
    Task<VideoPlaybackOutcome> PlayToCompletionAsync(
        string filePath,
        CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}

internal enum VideoPlaybackOutcome
{
    Completed = 0,
    Failed = 1,
    Canceled = 2,
}
