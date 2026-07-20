using System.Windows;
using System.Windows.Media;

namespace KeyDeckStudio.Windows.Processes;

internal sealed class WpfAudioPlayer : IAudioPlayer
{
    private MediaPlayer? currentPlayer;

    public async Task<bool> PlayAsync(string filePath, CancellationToken cancellationToken)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        return await dispatcher.InvokeAsync(() =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            currentPlayer?.Stop();
            currentPlayer?.Close();
            currentPlayer = new MediaPlayer();
            currentPlayer.Open(new Uri(filePath, UriKind.Absolute));
            currentPlayer.Play();
            return true;
        });
    }
}
