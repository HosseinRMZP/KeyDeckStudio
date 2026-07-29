using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;
using Microsoft.Win32;

namespace KeyDeckStudio.App.ViewModels;

public sealed class MediaLibraryViewModel
{
    private readonly ILocalMediaCatalog audioCatalog;
    private readonly ILocalVideoCatalog videoCatalog;

    public MediaLibraryViewModel(
        ILocalMediaCatalog audioCatalog,
        ILocalVideoCatalog videoCatalog)
    {
        this.audioCatalog = audioCatalog;
        this.videoCatalog = videoCatalog;
        ImportAudioCommand = new AsyncRelayCommand(_ => ImportAudioAsync());
        ImportVideoCommand = new AsyncRelayCommand(_ => ImportVideoAsync());
    }

    public ObservableCollection<MediaLibraryItemViewModel> Items { get; } = [];

    public ICommand ImportAudioCommand { get; }

    public ICommand ImportVideoCommand { get; }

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
}

public sealed class MediaLibraryItemViewModel(LocalMediaAsset asset)
{
    public string DisplayName { get; } = asset.DisplayName;

    public string KindText { get; } =
        asset.Kind == LocalMediaKind.Audio ? "VOICE / SOUND" : "VIDEO MEME";

    public string Detail { get; } =
        $"{asset.FileExtension.TrimStart('.').ToUpperInvariant()} · " +
        $"{Math.Max(1, asset.SizeBytes / 1024):N0} KB · stored privately";
}
