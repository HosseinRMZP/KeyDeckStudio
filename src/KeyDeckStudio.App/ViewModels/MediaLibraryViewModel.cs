using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;
using Microsoft.Win32;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class MediaLibraryViewModel : ObservableObject
{
    private readonly ILocalMediaCatalog audioCatalog;
    private readonly ILocalVideoCatalog videoCatalog;
    private readonly ILocalMediaPlaylistRepository playlistRepository;
    private readonly AsyncRelayCommand createPlaylistCommand;
    private readonly AsyncRelayCommand addToPlaylistCommand;
    private MediaLibraryItemViewModel? selectedItem;
    private MediaPlaylistViewModel? selectedPlaylist;
    private string playlistName = string.Empty;

    internal MediaLibraryViewModel(
        ILocalMediaCatalog audioCatalog,
        ILocalVideoCatalog videoCatalog,
        ILocalMediaPlaylistRepository playlistRepository)
    {
        this.audioCatalog = audioCatalog;
        this.videoCatalog = videoCatalog;
        this.playlistRepository = playlistRepository;
        ImportAudioCommand = new AsyncRelayCommand(_ => ImportAudioAsync());
        ImportVideoCommand = new AsyncRelayCommand(_ => ImportVideoAsync());
        createPlaylistCommand = new AsyncRelayCommand(
            _ => CreatePlaylistAsync(),
            _ => CanCreatePlaylist());
        addToPlaylistCommand = new AsyncRelayCommand(
            _ => AddToPlaylistAsync(),
            _ => SelectedItem is not null && SelectedPlaylist is not null);
        CreatePlaylistCommand = createPlaylistCommand;
        AddToPlaylistCommand = addToPlaylistCommand;
    }

    public ObservableCollection<MediaLibraryItemViewModel> Items { get; } = [];

    public ObservableCollection<MediaPlaylistViewModel> Playlists { get; } = [];

    public ICommand ImportAudioCommand { get; }

    public ICommand ImportVideoCommand { get; }

    public ICommand CreatePlaylistCommand { get; }

    public ICommand AddToPlaylistCommand { get; }

    public MediaLibraryItemViewModel? SelectedItem
    {
        get => selectedItem;
        set
        {
            if (SetProperty(ref selectedItem, value))
            {
                addToPlaylistCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public MediaPlaylistViewModel? SelectedPlaylist
    {
        get => selectedPlaylist;
        set
        {
            if (SetProperty(ref selectedPlaylist, value))
            {
                addToPlaylistCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string PlaylistName
    {
        get => playlistName;
        set
        {
            if (SetProperty(ref playlistName, value))
            {
                createPlaylistCommand.RaiseCanExecuteChanged();
            }
        }
    }

    internal async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var audio = await audioCatalog.ListAsync(cancellationToken);
        var video = await videoCatalog.ListAsync(cancellationToken);
        Items.Clear();
        foreach (var asset in audio.Concat(video)
                     .OrderByDescending(asset => asset.ImportedAtUtc)
                     .ThenBy(asset => asset.ReferenceId, StringComparer.Ordinal))
        {
            Items.Add(new MediaLibraryItemViewModel(asset));
        }

        var playlists = await playlistRepository.ListAsync(cancellationToken);
        Playlists.Clear();
        foreach (var playlist in playlists)
        {
            Playlists.Add(new MediaPlaylistViewModel(playlist));
        }

        SelectedPlaylist = Playlists.FirstOrDefault();
    }

    private async Task ImportAudioAsync()
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Multiselect = false,
            Filter = "Audio files (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma",
            Title = "Import a voice or sound",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        await ImportAudioPathAsync(dialog.FileName, CancellationToken.None);
    }

    private async Task ImportVideoAsync()
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Multiselect = false,
            Filter = "Video memes (*.mp4;*.webm)|*.mp4;*.webm",
            Title = "Import a video meme",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        await ImportVideoPathAsync(dialog.FileName, CancellationToken.None);
    }

    internal async Task<bool> ImportAudioPathAsync(
        string path,
        CancellationToken cancellationToken) =>
        AddImported(await audioCatalog.ImportAudioAsync(path, cancellationToken));

    internal async Task<bool> ImportVideoPathAsync(
        string path,
        CancellationToken cancellationToken) =>
        AddImported(await videoCatalog.ImportVideoAsync(path, cancellationToken));

    private bool AddImported(LocalMediaImportResult result)
    {
        if (result.IsImported && result.Asset is { } asset)
        {
            Items.Insert(0, new MediaLibraryItemViewModel(asset));
            return true;
        }

        return false;
    }

    private bool CanCreatePlaylist()
    {
        try
        {
            LocalMediaPlaylist.ValidateName(PlaylistName);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    internal async Task<bool> CreatePlaylistAsync()
    {
        if (!CanCreatePlaylist())
        {
            return false;
        }

        var result = await playlistRepository.CreateAsync(
            new LocalMediaPlaylistCreateRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                PlaylistName,
                LocalMediaPlaylistKind.Mixed,
                DateTimeOffset.UtcNow),
            CancellationToken.None);
        if (result.Playlist is not { } playlist)
        {
            return false;
        }

        var viewModel = new MediaPlaylistViewModel(playlist);
        Playlists.Insert(0, viewModel);
        SelectedPlaylist = viewModel;
        PlaylistName = string.Empty;
        return true;
    }

    internal async Task<bool> AddToPlaylistAsync()
    {
        if (SelectedItem is not { } item || SelectedPlaylist is not { } playlist)
        {
            return false;
        }

        var result = await playlistRepository.ApplyAsync(
            playlist.PlaylistId,
            new LocalMediaPlaylistMutation(
                Guid.NewGuid(),
                playlist.Revision,
                LocalMediaPlaylistMutationKind.AddItem,
                ItemId: Guid.NewGuid(),
                MediaReferenceId: item.ReferenceId,
                MediaKind: item.Kind),
            CancellationToken.None);
        if (result.Playlist is { } updated)
        {
            playlist.Update(updated);
            return true;
        }

        return false;
    }
}

internal sealed class MediaLibraryItemViewModel(LocalMediaAsset asset)
{
    internal string ReferenceId { get; } = asset.ReferenceId;

    internal LocalMediaKind Kind { get; } = asset.Kind;

    public string DisplayName { get; } = asset.DisplayName;

    public string KindText { get; } =
        asset.Kind == LocalMediaKind.Audio ? "VOICE / SOUND" : "VIDEO MEME";

    public string Detail { get; } =
        $"{asset.FileExtension.TrimStart('.').ToUpperInvariant()} · " +
        $"{Math.Max(1, asset.SizeBytes / 1024):N0} KB · stored privately";
}

internal sealed class MediaPlaylistViewModel : ObservableObject
{
    private long revision;
    private int itemCount;

    internal MediaPlaylistViewModel(LocalMediaPlaylist playlist)
    {
        PlaylistId = playlist.PlaylistId;
        Name = playlist.Name;
        revision = playlist.Revision;
        itemCount = playlist.Items.Count;
    }

    internal Guid PlaylistId { get; }

    internal long Revision => revision;

    public string Name { get; }

    public int ItemCount
    {
        get => itemCount;
        private set => SetProperty(ref itemCount, value);
    }

    public string Detail => $"{ItemCount} item(s)";

    internal void Update(LocalMediaPlaylist playlist)
    {
        revision = playlist.Revision;
        ItemCount = playlist.Items.Count;
        OnPropertyChanged(nameof(Detail));
    }
}
