namespace KeyDeckStudio.Windows.Processes;

internal interface IAudioPlayer
{
    Task<bool> PlayAsync(string filePath, CancellationToken cancellationToken);
}
