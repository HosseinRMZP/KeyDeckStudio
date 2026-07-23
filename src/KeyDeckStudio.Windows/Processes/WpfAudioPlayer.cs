using System.Windows;
using System.Windows.Media;

namespace KeyDeckStudio.Windows.Processes;

internal sealed class WpfAudioPlayer : IAudioPlayer
{
    private AudioSession? currentSession;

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

            CompleteCurrent(AudioPlaybackOutcome.Canceled);
            var player = new MediaPlayer();
            var session = new AudioSession(player);
            currentSession = session;
            player.MediaEnded += (_, _) => Complete(session, AudioPlaybackOutcome.Completed);
            player.MediaFailed += (_, _) => Complete(session, AudioPlaybackOutcome.Failed);
            player.Open(new Uri(filePath, UriKind.Absolute));
            player.Play();
            return true;
        });
    }

    public async Task<AudioPlaybackOutcome> WaitForCompletionAsync(CancellationToken cancellationToken)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            return AudioPlaybackOutcome.NoActiveSession;
        }

        var completion = await dispatcher.InvokeAsync(
            () => currentSession?.Completion.Task,
            System.Windows.Threading.DispatcherPriority.Normal,
            cancellationToken);
        return completion is null
            ? AudioPlaybackOutcome.NoActiveSession
            : await completion.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            return;
        }

        await dispatcher.InvokeAsync(
            () => CompleteCurrent(AudioPlaybackOutcome.Canceled),
            System.Windows.Threading.DispatcherPriority.Normal,
            cancellationToken);
    }

    private void CompleteCurrent(AudioPlaybackOutcome outcome)
    {
        if (currentSession is { } session)
        {
            Complete(session, outcome);
        }
    }

    private static void Complete(AudioSession session, AudioPlaybackOutcome outcome)
    {
        if (session.Completion.Task.IsCompleted)
        {
            return;
        }

        session.Player.Stop();
        session.Player.Close();
        session.Completion.TrySetResult(outcome);
    }

    private sealed class AudioSession(MediaPlayer player)
    {
        internal MediaPlayer Player { get; } = player;

        internal TaskCompletionSource<AudioPlaybackOutcome> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
