using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Core.Actions;

/// <summary>Plays one controlled local audio asset by opaque catalog reference.</summary>
public sealed class PlayControlledAudioAction : BindingAction
{
    /// <summary>Initializes a controlled local audio playback action.</summary>
    public PlayControlledAudioAction(string mediaReferenceId)
    {
        if (!LocalMediaReferencePolicy.Matches(mediaReferenceId, LocalMediaKind.Audio))
        {
            throw new ArgumentException(
                "A valid controlled audio reference is required.",
                nameof(mediaReferenceId));
        }

        MediaReferenceId = mediaReferenceId;
    }

    /// <summary>Gets the opaque controlled local audio reference.</summary>
    public string MediaReferenceId { get; }
}
