namespace KeyDeckStudio.Core.Actions;

/// <summary>
/// Describes the terminal state of an action execution attempt.
/// </summary>
public enum ActionExecutionStatus
{
    /// <summary>The action completed successfully.</summary>
    Succeeded = 0,

    /// <summary>The action failed.</summary>
    Failed = 1,

    /// <summary>The action was canceled.</summary>
    Canceled = 2,

    /// <summary>The action exceeded its permitted execution time.</summary>
    TimedOut = 3,
}
