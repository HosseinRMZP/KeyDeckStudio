namespace KeyDeckStudio.Core.Actions;

/// <summary>Plays one reviewed controlled local video and waits for completion.</summary>
public sealed class PlayVideoAction : BindingAction
{
    /// <summary>Initializes a local video playback action.</summary>
    public PlayVideoAction(string mediaReferenceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaReferenceId);
        MediaReferenceId = mediaReferenceId;
    }

    /// <summary>Gets the opaque controlled local video reference.</summary>
    public string MediaReferenceId { get; }
}
