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
    private readonly AsyncRelayCommand renamePlaylistCommand;
    private readonly AsyncRelayCommand removePlaylistItemCommand;
    private readonly AsyncRelayCommand movePlaylistItemUpCommand;
    private readonly AsyncRelayCommand movePlaylistItemDownCommand;
    private readonly AsyncRelayCommand deletePlaylistCommand;
    private readonly AsyncRelayCommand assignLibraryItemCommand;
    private readonly AsyncRelayCommand assignPlaylistItemCommand;
    private Func<string, LocalMediaKind, Task<bool>>? assignControlledMedia;
    private MediaLibraryItemViewModel? selectedItem;
    private MediaPlaylistViewModel? selectedPlaylist;
    private MediaPlaylistItemViewModel? selectedPlaylistItem;
    private string playlistName = string.Empty;
    private string editedPlaylistName = string.Empty;
    private string assignmentStatus = string.Empty;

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
        renamePlaylistCommand = new AsyncRelayCommand(
            _ => RenamePlaylistAsync(),
            _ => CanRenamePlaylist());
        removePlaylistItemCommand = new AsyncRelayCommand(
            _ => RemovePlaylistItemAsync(),
            _ => SelectedPlaylist is not null && SelectedPlaylistItem is not null);
        movePlaylistItemUpCommand = new AsyncRelayCommand(
            _ => MovePlaylistItemAsync(-1),
            _ => CanMovePlaylistItem(-1));
        movePlaylistItemDownCommand = new AsyncRelayCommand(
            _ => MovePlaylistItemAsync(1),
            _ => CanMovePlaylistItem(1));
        deletePlaylistCommand = new AsyncRelayCommand(
            _ => DeletePlaylistAsync(),
            _ => SelectedPlaylist is not null);
        assignLibraryItemCommand = new AsyncRelayCommand(
            _ => AssignLibraryItemAsync(),
            _ => SelectedItem is not null && assignControlledMedia is not null);
        assignPlaylistItemCommand = new AsyncRelayCommand(
            _ => AssignPlaylistItemAsync(),
            _ => SelectedPlaylistItem is not null && assignControlledMedia is not null);
        CreatePlaylistCommand = createPlaylistCommand;
        AddToPlaylistCommand = addToPlaylistCommand;
        RenamePlaylistCommand = renamePlaylistCommand;
        RemovePlaylistItemCommand = removePlaylistItemCommand;
        MovePlaylistItemUpCommand = movePlaylistItemUpCommand;
        MovePlaylistItemDownCommand = movePlaylistItemDownCommand;
        DeletePlaylistCommand = deletePlaylistCommand;
        AssignLibraryItemCommand = assignLibraryItemCommand;
        AssignPlaylistItemCommand = assignPlaylistItemCommand;
    }

    public ObservableCollection<MediaLibraryItemViewModel> Items { get; } = [];

    public ObservableCollection<MediaPlaylistViewModel> Playlists { get; } = [];

    public ICommand ImportAudioCommand { get; }

    public ICommand ImportVideoCommand { get; }

    public ICommand CreatePlaylistCommand { get; }

    public ICommand AddToPlaylistCommand { get; }

    public ICommand RenamePlaylistCommand { get; }

    public ICommand RemovePlaylistItemCommand { get; }

    public ICommand MovePlaylistItemUpCommand { get; }

    public ICommand MovePlaylistItemDownCommand { get; }

    public ICommand DeletePlaylistCommand { get; }

    public ICommand AssignLibraryItemCommand { get; }

    public ICommand AssignPlaylistItemCommand { get; }

    public MediaLibraryItemViewModel? SelectedItem
    {
        get => selectedItem;
        set
        {
            if (SetProperty(ref selectedItem, value))
            {
                addToPlaylistCommand.RaiseCanExecuteChanged();
                assignLibraryItemCommand.RaiseCanExecuteChanged();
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
                SelectedPlaylistItem = null;
                EditedPlaylistName = value?.Name ?? string.Empty;
                addToPlaylistCommand.RaiseCanExecuteChanged();
                RaisePlaylistCommandStates();
                assignPlaylistItemCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public MediaPlaylistItemViewModel? SelectedPlaylistItem
    {
        get => selectedPlaylistItem;
        set
        {
            if (SetProperty(ref selectedPlaylistItem, value))
            {
                RaisePlaylistCommandStates();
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

    public string EditedPlaylistName
    {
        get => editedPlaylistName;
        set
        {
            if (SetProperty(ref editedPlaylistName, value))
            {
                renamePlaylistCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string AssignmentStatus
    {
        get => assignmentStatus;
        private set => SetProperty(ref assignmentStatus, value);
    }

    internal void ConfigureControlledMediaAssignment(
        Func<string, LocalMediaKind, Task<bool>> assignment)
    {
        assignControlledMedia = assignment ??
            throw new ArgumentNullException(nameof(assignment));
        assignLibraryItemCommand.RaiseCanExecuteChanged();
        assignPlaylistItemCommand.RaiseCanExecuteChanged();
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
            Playlists.Add(new MediaPlaylistViewModel(playlist, ResolveDisplayName));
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

        var viewModel = new MediaPlaylistViewModel(playlist, ResolveDisplayName);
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
            playlist.Update(updated, ResolveDisplayName);
            return true;
        }

        return false;
    }

    private bool CanRenamePlaylist()
    {
        if (SelectedPlaylist is null ||
            string.Equals(EditedPlaylistName, SelectedPlaylist.Name, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            LocalMediaPlaylist.ValidateName(EditedPlaylistName);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    internal async Task<bool> RenamePlaylistAsync()
    {
        if (!CanRenamePlaylist() || SelectedPlaylist is not { } playlist)
        {
            return false;
        }

        return await ApplyPlaylistMutationAsync(
            playlist,
            new LocalMediaPlaylistMutation(
                Guid.NewGuid(),
                playlist.Revision,
                LocalMediaPlaylistMutationKind.Rename,
                Name: EditedPlaylistName));
    }

    internal async Task<bool> RemovePlaylistItemAsync()
    {
        if (SelectedPlaylist is not { } playlist ||
            SelectedPlaylistItem is not { } item)
        {
            return false;
        }

        var applied = await ApplyPlaylistMutationAsync(
            playlist,
            new LocalMediaPlaylistMutation(
                Guid.NewGuid(),
                playlist.Revision,
                LocalMediaPlaylistMutationKind.RemoveItem,
                ItemId: item.ItemId));
        if (applied)
        {
            SelectedPlaylistItem = null;
        }

        return applied;
    }

    internal async Task<bool> MovePlaylistItemAsync(int offset)
    {
        if (SelectedPlaylist is not { } playlist ||
            SelectedPlaylistItem is not { } item)
        {
            return false;
        }

        var currentIndex = playlist.Items.IndexOf(item);
        var destination = currentIndex + offset;
        if (destination < 0 || destination >= playlist.Items.Count)
        {
            return false;
        }

        var applied = await ApplyPlaylistMutationAsync(
            playlist,
            new LocalMediaPlaylistMutation(
                Guid.NewGuid(),
                playlist.Revision,
                LocalMediaPlaylistMutationKind.ReorderItem,
                ItemId: item.ItemId,
                DestinationIndex: destination));
        if (applied)
        {
            SelectedPlaylistItem = playlist.Items[destination];
        }

        return applied;
    }

    internal async Task<bool> DeletePlaylistAsync()
    {
        if (SelectedPlaylist is not { } playlist)
        {
            return false;
        }

        var status = await playlistRepository.DeleteAsync(
            playlist.PlaylistId,
            playlist.Revision,
            CancellationToken.None);
        if (status != LocalMediaPlaylistDeleteStatus.Deleted)
        {
            return false;
        }

        var index = Playlists.IndexOf(playlist);
        Playlists.Remove(playlist);
        SelectedPlaylist = Playlists.Count == 0
            ? null
            : Playlists[Math.Min(index, Playlists.Count - 1)];
        return true;
    }

    private async Task<bool> ApplyPlaylistMutationAsync(
        MediaPlaylistViewModel playlist,
        LocalMediaPlaylistMutation mutation)
    {
        var result = await playlistRepository.ApplyAsync(
            playlist.PlaylistId,
            mutation,
            CancellationToken.None);
        if (result.Playlist is not { } updated)
        {
            return false;
        }

        playlist.Update(updated, ResolveDisplayName);
        EditedPlaylistName = playlist.Name;
        RaisePlaylistCommandStates();
        return true;
    }

    private string ResolveDisplayName(string referenceId) =>
        Items.FirstOrDefault(item =>
            string.Equals(item.ReferenceId, referenceId, StringComparison.Ordinal))?.DisplayName ??
        referenceId;

    private bool CanMovePlaylistItem(int offset)
    {
        if (SelectedPlaylist is not { } playlist ||
            SelectedPlaylistItem is not { } item)
        {
            return false;
        }

        var destination = playlist.Items.IndexOf(item) + offset;
        return destination >= 0 && destination < playlist.Items.Count;
    }

    private void RaisePlaylistCommandStates()
    {
        renamePlaylistCommand.RaiseCanExecuteChanged();
        removePlaylistItemCommand.RaiseCanExecuteChanged();
        movePlaylistItemUpCommand.RaiseCanExecuteChanged();
        movePlaylistItemDownCommand.RaiseCanExecuteChanged();
        deletePlaylistCommand.RaiseCanExecuteChanged();
    }

    internal Task<bool> AssignLibraryItemAsync() =>
        SelectedItem is { } item
            ? AssignAsync(item.ReferenceId, item.Kind, item.DisplayName)
            : Task.FromResult(false);

    internal Task<bool> AssignPlaylistItemAsync() =>
        SelectedPlaylistItem is { } item
            ? AssignAsync(item.ReferenceId, item.Kind, item.DisplayName)
            : Task.FromResult(false);

    private async Task<bool> AssignAsync(
        string referenceId,
        LocalMediaKind kind,
        string displayName)
    {
        if (assignControlledMedia is null)
        {
            return false;
        }

        var assigned = await assignControlledMedia(referenceId, kind);
        AssignmentStatus = assigned
            ? $"✓ {displayName}"
            : "⚠";
        return assigned;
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
    private string name;
    private long revision;
    private int itemCount;

    internal MediaPlaylistViewModel(
        LocalMediaPlaylist playlist,
        Func<string, string> resolveDisplayName)
    {
        PlaylistId = playlist.PlaylistId;
        name = playlist.Name;
        revision = playlist.Revision;
        itemCount = playlist.Items.Count;
        ReplaceItems(playlist, resolveDisplayName);
    }

    internal Guid PlaylistId { get; }

    internal long Revision => revision;

    public string Name
    {
        get => name;
        private set => SetProperty(ref name, value);
    }

    public ObservableCollection<MediaPlaylistItemViewModel> Items { get; } = [];

    public int ItemCount
    {
        get => itemCount;
        private set => SetProperty(ref itemCount, value);
    }

    public string Detail => $"{ItemCount} item(s)";

    internal void Update(
        LocalMediaPlaylist playlist,
        Func<string, string> resolveDisplayName)
    {
        Name = playlist.Name;
        revision = playlist.Revision;
        ItemCount = playlist.Items.Count;
        ReplaceItems(playlist, resolveDisplayName);
        OnPropertyChanged(nameof(Detail));
    }

    private void ReplaceItems(
        LocalMediaPlaylist playlist,
        Func<string, string> resolveDisplayName)
    {
        Items.Clear();
        foreach (var item in playlist.Items)
        {
            Items.Add(new MediaPlaylistItemViewModel(
                item.ItemId,
                resolveDisplayName(item.MediaReferenceId),
                item.MediaReferenceId,
                item.Kind));
        }
    }
}

internal sealed class MediaPlaylistItemViewModel(
    Guid itemId,
    string displayName,
    string referenceId,
    LocalMediaKind kind)
{
    internal Guid ItemId { get; } = itemId;

    internal string ReferenceId { get; } = referenceId;

    internal LocalMediaKind Kind { get; } = kind;

    public string DisplayName { get; } = displayName;

    public string Detail { get; } =
        $"{(kind == LocalMediaKind.Audio ? "VOICE / SOUND" : "VIDEO MEME")} · {referenceId}";
}
