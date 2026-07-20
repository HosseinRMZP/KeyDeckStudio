namespace KeyDeckStudio.Core.Actions;

/// <summary>Plays one explicitly selected local audio file.</summary>
public sealed class PlayAudioAction : BindingAction
{
    /// <summary>Initializes a local audio playback action.</summary>
    /// <param name="filePath">Absolute path to an approved local audio file.</param>
    public PlayAudioAction(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    /// <summary>Gets the approved local audio file path.</summary>
    public string FilePath { get; }
}
