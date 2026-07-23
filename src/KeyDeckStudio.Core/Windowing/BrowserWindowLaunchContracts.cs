namespace KeyDeckStudio.Core.Windowing;

/// <summary>Closed browser-window isolation semantics.</summary>
public enum BrowserWindowLaunchMode
{
    /// <summary>Require a distinct new browser window for later exact discovery.</summary>
    NewWindow = 0,
}

/// <summary>One reviewed, bounded browser launch intent with no executable path or argument string.</summary>
public sealed class BrowserWindowLaunchRequest
{
    /// <summary>Smallest supported launch/discovery timeout.</summary>
    public const int MinimumTimeoutMilliseconds = 100;

    /// <summary>Largest supported launch/discovery timeout.</summary>
    public const int MaximumTimeoutMilliseconds = 30_000;

    /// <summary>Initializes one strictly validated reviewed launch intent.</summary>
    public BrowserWindowLaunchRequest(
        Guid launchOperationId,
        Guid planId,
        Guid stepId,
        string applicationReferenceId,
        string destination,
        BrowserWindowLaunchMode mode,
        int timeoutMilliseconds)
    {
        if (launchOperationId == Guid.Empty)
        {
            throw new ArgumentException("A launch operation ID is required.", nameof(launchOperationId));
        }

        if (planId == Guid.Empty)
        {
            throw new ArgumentException("A reviewed plan ID is required.", nameof(planId));
        }

        if (stepId == Guid.Empty)
        {
            throw new ArgumentException("A reviewed step ID is required.", nameof(stepId));
        }

        if (string.IsNullOrWhiteSpace(applicationReferenceId) ||
            applicationReferenceId != applicationReferenceId.Trim() ||
            applicationReferenceId.Length > 128 ||
            applicationReferenceId.Any(char.IsControl))
        {
            throw new ArgumentException(
                "A bounded opaque browser application reference is required.",
                nameof(applicationReferenceId));
        }

        if (!Actions.ApprovedWebsitePolicy.TryNormalize(destination, out var normalizedDestination))
        {
            throw new ArgumentException(
                "A credential-free absolute HTTPS destination is required.",
                nameof(destination));
        }

        if (mode != BrowserWindowLaunchMode.NewWindow)
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (timeoutMilliseconds is < MinimumTimeoutMilliseconds or > MaximumTimeoutMilliseconds)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));
        }

        LaunchOperationId = launchOperationId;
        PlanId = planId;
        StepId = stepId;
        ApplicationReferenceId = applicationReferenceId;
        Destination = normalizedDestination;
        Mode = mode;
        TimeoutMilliseconds = timeoutMilliseconds;
    }

    /// <summary>Gets the caller-owned idempotency identity.</summary>
    public Guid LaunchOperationId { get; }

    /// <summary>Gets the exact reviewed plan identity.</summary>
    public Guid PlanId { get; }

    /// <summary>Gets the exact reviewed step identity.</summary>
    public Guid StepId { get; }

    /// <summary>Gets the opaque browser resource reference, never an executable path.</summary>
    public string ApplicationReferenceId { get; }

    /// <summary>Gets the separately normalized HTTPS destination.</summary>
    public string Destination { get; }

    /// <summary>Gets the required closed new-window mode.</summary>
    public BrowserWindowLaunchMode Mode { get; }

    /// <summary>Gets the bounded total launch/discovery timeout.</summary>
    public int TimeoutMilliseconds { get; }
}

/// <summary>Closed outcomes from a future browser-window launch boundary.</summary>
public enum BrowserWindowLaunchStatus
{
    /// <summary>A new process identity was captured for exact window discovery.</summary>
    Launched = 0,

    /// <summary>The production feature gate rejected the request.</summary>
    Disabled = 1,

    /// <summary>The operation was cancelled before a receipt was produced.</summary>
    Cancelled = 2,

    /// <summary>The opaque browser application reference could not be resolved.</summary>
    ApplicationNotFound = 3,

    /// <summary>The bounded operation timed out.</summary>
    TimedOut = 4,

    /// <summary>The platform rejected process start.</summary>
    StartFailed = 5,

    /// <summary>Process start did not yield a trustworthy exact identity.</summary>
    IdentityUnavailable = 6,
}

/// <summary>Safe launch result containing an identity only on success.</summary>
public sealed class BrowserWindowLaunchResult
{
    private BrowserWindowLaunchResult(
        BrowserWindowLaunchStatus status,
        LaunchedProcessIdentity? process)
    {
        Status = status;
        Process = process;
    }

    /// <summary>Gets the closed launch status.</summary>
    public BrowserWindowLaunchStatus Status { get; }

    /// <summary>Gets the exact successful process receipt, otherwise null.</summary>
    public LaunchedProcessIdentity? Process { get; }

    /// <summary>Creates a successful exact process receipt.</summary>
    public static BrowserWindowLaunchResult Launched(LaunchedProcessIdentity process)
    {
        ArgumentNullException.ThrowIfNull(process);
        return new BrowserWindowLaunchResult(BrowserWindowLaunchStatus.Launched, process);
    }

    /// <summary>Creates a closed failure without process/platform details.</summary>
    public static BrowserWindowLaunchResult Failed(BrowserWindowLaunchStatus status)
    {
        if (status == BrowserWindowLaunchStatus.Launched || !Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new BrowserWindowLaunchResult(status, null);
    }
}
