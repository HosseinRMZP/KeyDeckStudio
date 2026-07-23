using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeyDeckStudio.Windows.Processes;

internal sealed class WpfVideoPlayer : IVideoPlayer
{
    private PlaybackSession? currentSession;

    public async Task<VideoPlaybackOutcome> PlayToCompletionAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || cancellationToken.IsCancellationRequested)
        {
            return VideoPlaybackOutcome.Canceled;
        }

        var session = await dispatcher.InvokeAsync(
            () => StartSession(filePath, cancellationToken),
            DispatcherPriority.Normal,
            cancellationToken);
        return await session.Completion.Task.ConfigureAwait(false);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            return;
        }

        await dispatcher.InvokeAsync(
            () => CompleteCurrent(VideoPlaybackOutcome.Canceled),
            DispatcherPriority.Normal,
            cancellationToken);
    }

    private PlaybackSession StartSession(string filePath, CancellationToken cancellationToken)
    {
        CompleteCurrent(VideoPlaybackOutcome.Canceled);

        var player = new MediaElement
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Manual,
            Stretch = Stretch.Uniform,
            Source = new Uri(filePath, UriKind.Absolute),
        };
        var window = new Window
        {
            Title = "KeyDeck Studio Video",
            Width = 960,
            Height = 540,
            MinWidth = 320,
            MinHeight = 180,
            Background = Brushes.Black,
            Content = player,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        var session = new PlaybackSession(window, player);
        currentSession = session;
        player.MediaEnded += (_, _) => Complete(session, VideoPlaybackOutcome.Completed);
        player.MediaFailed += (_, _) => Complete(session, VideoPlaybackOutcome.Failed);
        window.Closed += (_, _) => Complete(session, VideoPlaybackOutcome.Canceled, closeWindow: false);
        session.CancellationRegistration = cancellationToken.Register(() =>
            window.Dispatcher.BeginInvoke(() => Complete(session, VideoPlaybackOutcome.Canceled)));

        window.Show();
        player.Play();
        return session;
    }

    private void CompleteCurrent(VideoPlaybackOutcome outcome)
    {
        if (currentSession is { } session)
        {
            Complete(session, outcome);
        }
    }

    private void Complete(
        PlaybackSession session,
        VideoPlaybackOutcome outcome,
        bool closeWindow = true)
    {
        if (!ReferenceEquals(currentSession, session) || session.Completion.Task.IsCompleted)
        {
            return;
        }

        currentSession = null;
        session.CancellationRegistration.Dispose();
        session.Player.Stop();
        session.Player.Source = null;
        if (closeWindow && session.Window.IsVisible)
        {
            session.Window.Close();
        }

        session.Completion.TrySetResult(outcome);
    }

    private sealed class PlaybackSession(Window window, MediaElement player)
    {
        internal Window Window { get; } = window;

        internal MediaElement Player { get; } = player;

        internal TaskCompletionSource<VideoPlaybackOutcome> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal CancellationTokenRegistration CancellationRegistration { get; set; }
    }
}
