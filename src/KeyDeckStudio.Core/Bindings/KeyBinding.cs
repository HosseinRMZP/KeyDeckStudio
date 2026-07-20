using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Core.Bindings;

/// <summary>
/// Associates one exact device/key trigger with one application-launch action.
/// </summary>
public sealed class KeyBinding
{
    /// <summary>
    /// Initializes a Phase 1 key binding.
    /// </summary>
    /// <param name="id">Persistent binding identifier.</param>
    /// <param name="deviceId">Stable identifier of the originating keyboard.</param>
    /// <param name="trigger">Exact key identity and transition.</param>
    /// <param name="action">Application launch definition.</param>
    /// <param name="isEnabled">Whether this binding may execute.</param>
    /// <param name="allowRepeat">Whether keyboard-repeat events may execute the action.</param>
    public KeyBinding(
        Guid id,
        string deviceId,
        KeyTrigger trigger,
        BindingAction action,
        bool isEnabled = true,
        bool allowRepeat = false)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A binding identifier cannot be empty.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(action);

        Id = id;
        DeviceId = deviceId;
        Trigger = trigger;
        Action = action;
        IsEnabled = isEnabled;
        AllowRepeat = allowRepeat;
    }

    /// <summary>Gets the persistent binding identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the stable identifier of the required keyboard.</summary>
    public string DeviceId { get; }

    /// <summary>Gets the exact key identity and transition.</summary>
    public KeyTrigger Trigger { get; }

    /// <summary>Gets the application launch definition.</summary>
    public BindingAction Action { get; }

    /// <summary>Gets a value indicating whether this binding may execute.</summary>
    public bool IsEnabled { get; }

    /// <summary>Gets a value indicating whether repeat events may execute the action.</summary>
    public bool AllowRepeat { get; }

    /// <summary>
    /// Determines whether a normalized event exactly matches this binding.
    /// </summary>
    /// <param name="keyEvent">Normalized event to evaluate.</param>
    /// <returns><see langword="true"/> when the binding is enabled and the device and key fields match exactly.</returns>
    public bool Matches(NormalizedKeyEvent keyEvent) =>
        IsEnabled &&
        string.Equals(DeviceId, keyEvent.DeviceId, StringComparison.Ordinal) &&
        Trigger.Matches(keyEvent) &&
        (!ContainsTextAction(Action) || Trigger.VirtualKey == keyEvent.VirtualKey);

    private static bool ContainsTextAction(BindingAction action) =>
        action is InsertTextAction || action is SequenceAction { StartsWithText: true };
}
