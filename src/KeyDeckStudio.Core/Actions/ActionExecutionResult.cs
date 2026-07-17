namespace KeyDeckStudio.Core.Actions;

/// <summary>
/// Represents a bounded, serializable summary of an action execution.
/// </summary>
public sealed class ActionExecutionResult
{
    /// <summary>Maximum length retained for a human-readable result message.</summary>
    public const int MaximumMessageLength = 2_048;

    /// <summary>Maximum length retained for a machine-readable error code.</summary>
    public const int MaximumErrorCodeLength = 128;

    /// <summary>
    /// Initializes an action execution result.
    /// </summary>
    /// <param name="status">Terminal execution status.</param>
    /// <param name="message">Safe human-readable summary that contains no secrets.</param>
    /// <param name="errorCode">Optional stable error code.</param>
    public ActionExecutionResult(ActionExecutionStatus status, string message, string? errorCode = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(message.Length, MaximumMessageLength);

        if (errorCode is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(errorCode.Length, MaximumErrorCodeLength);
        }

        Status = status;
        Message = message;
        ErrorCode = errorCode;
    }

    /// <summary>Gets the terminal execution status.</summary>
    public ActionExecutionStatus Status { get; }

    /// <summary>Gets the safe human-readable result summary.</summary>
    public string Message { get; }

    /// <summary>Gets the optional machine-readable error code.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a value indicating whether the action succeeded.</summary>
    public bool IsSuccess => Status == ActionExecutionStatus.Succeeded;

    /// <summary>Creates a successful result.</summary>
    /// <param name="message">Safe human-readable result summary.</param>
    /// <returns>A successful execution result.</returns>
    public static ActionExecutionResult Success(string message = "Action completed.") =>
        new(ActionExecutionStatus.Succeeded, message);

    /// <summary>Creates a failed result.</summary>
    /// <param name="errorCode">Stable error code.</param>
    /// <param name="message">Safe human-readable failure summary.</param>
    /// <returns>A failed execution result.</returns>
    public static ActionExecutionResult Failure(string errorCode, string message) =>
        new(ActionExecutionStatus.Failed, message, errorCode);

    /// <summary>Creates a canceled result.</summary>
    /// <param name="message">Safe human-readable cancellation summary.</param>
    /// <returns>A canceled execution result.</returns>
    public static ActionExecutionResult Canceled(string message = "Action was canceled.") =>
        new(ActionExecutionStatus.Canceled, message);

    /// <summary>Creates a timed-out result.</summary>
    /// <param name="message">Safe human-readable timeout summary.</param>
    /// <returns>A timed-out execution result.</returns>
    public static ActionExecutionResult TimedOut(string message = "Action timed out.") =>
        new(ActionExecutionStatus.TimedOut, message);
}
