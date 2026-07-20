namespace KeyDeckStudio.Core.Actions;

/// <summary>Waits for a short bounded interval inside a reviewed action sequence.</summary>
public sealed class DelayAction : BindingAction
{
    /// <summary>Smallest accepted delay.</summary>
    public const int MinimumMilliseconds = 50;

    /// <summary>Largest accepted delay for one step.</summary>
    public const int MaximumMilliseconds = 10_000;

    /// <summary>Initializes a cancellable delay step.</summary>
    /// <param name="milliseconds">Delay duration in milliseconds.</param>
    public DelayAction(int milliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(milliseconds, MinimumMilliseconds);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(milliseconds, MaximumMilliseconds);
        Milliseconds = milliseconds;
    }

    /// <summary>Gets the reviewed delay duration in milliseconds.</summary>
    public int Milliseconds { get; }
}
