namespace KeyDeckStudio.Core.Actions;

/// <summary>Waits for the most recently started local media session to finish.</summary>
public sealed class WaitForMediaCompletionAction : BindingAction
{
    /// <summary>Shortest useful completion timeout.</summary>
    public const int MinimumTimeoutMilliseconds = 100;

    /// <summary>Longest completion timeout accepted by this action.</summary>
    public const int MaximumTimeoutMilliseconds = 120_000;

    /// <summary>Initializes a bounded media-completion wait.</summary>
    public WaitForMediaCompletionAction(int timeoutMilliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            timeoutMilliseconds,
            MinimumTimeoutMilliseconds);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            timeoutMilliseconds,
            MaximumTimeoutMilliseconds);
        TimeoutMilliseconds = timeoutMilliseconds;
    }

    /// <summary>Gets the maximum time to wait for completion.</summary>
    public int TimeoutMilliseconds { get; }
}
