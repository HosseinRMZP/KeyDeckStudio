using System.Text.RegularExpressions;

namespace KeyDeckStudio.Core.Windowing;

/// <summary>Exact identity of a process launched by one reviewed operation.</summary>
public sealed class LaunchedProcessIdentity
{
    /// <summary>Initializes a PID-reuse-resistant launched process identity.</summary>
    public LaunchedProcessIdentity(
        Guid launchOperationId,
        int processId,
        DateTimeOffset processStartedAtUtc)
    {
        if (launchOperationId == Guid.Empty)
        {
            throw new ArgumentException("A launch operation ID is required.", nameof(launchOperationId));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);
        if (processStartedAtUtc == default || processStartedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "A UTC process start instant is required.",
                nameof(processStartedAtUtc));
        }

        LaunchOperationId = launchOperationId;
        ProcessId = processId;
        ProcessStartedAtUtc = processStartedAtUtc;
    }

    /// <summary>Gets the reviewed launch operation identity.</summary>
    public Guid LaunchOperationId { get; }

    /// <summary>Gets the positive process ID.</summary>
    public int ProcessId { get; }

    /// <summary>Gets the exact UTC process start instant used to reject PID reuse.</summary>
    public DateTimeOffset ProcessStartedAtUtc { get; }
}

/// <summary>
/// One ephemeral top-level window candidate. It intentionally contains no title or text.
/// </summary>
public sealed class TopLevelWindowCandidate
{
    /// <summary>Initializes one strictly bounded current-enumeration candidate.</summary>
    public TopLevelWindowCandidate(
        string windowToken,
        int processId,
        DateTimeOffset processStartedAtUtc,
        bool isVisible,
        bool hasOwner,
        bool isToolWindow,
        bool isCloaked)
    {
        if (!EphemeralWindowTokenPolicy.Matches(windowToken))
        {
            throw new ArgumentException("The ephemeral window token is invalid.", nameof(windowToken));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);
        if (processStartedAtUtc == default || processStartedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "A UTC process start instant is required.",
                nameof(processStartedAtUtc));
        }

        WindowToken = windowToken;
        ProcessId = processId;
        ProcessStartedAtUtc = processStartedAtUtc;
        IsVisible = isVisible;
        HasOwner = hasOwner;
        IsToolWindow = isToolWindow;
        IsCloaked = isCloaked;
    }

    /// <summary>Gets an opaque token valid only for the current discovery operation.</summary>
    public string WindowToken { get; }

    /// <summary>Gets the owning process ID.</summary>
    public int ProcessId { get; }

    /// <summary>Gets the owning process start instant.</summary>
    public DateTimeOffset ProcessStartedAtUtc { get; }

    /// <summary>Gets whether Windows currently reports the window visible.</summary>
    public bool IsVisible { get; }

    /// <summary>Gets whether the window has another top-level owner.</summary>
    public bool HasOwner { get; }

    /// <summary>Gets whether the window is a tool window.</summary>
    public bool IsToolWindow { get; }

    /// <summary>Gets whether Desktop Window Manager reports the window cloaked.</summary>
    public bool IsCloaked { get; }
}

/// <summary>Bounded request for exact single-window discovery.</summary>
public sealed class TopLevelWindowDiscoveryRequest
{
    /// <summary>Smallest supported discovery timeout.</summary>
    public static readonly TimeSpan MinimumTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>Largest supported discovery timeout.</summary>
    public static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Initializes a validated bounded discovery request.</summary>
    public TopLevelWindowDiscoveryRequest(
        LaunchedProcessIdentity process,
        TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (timeout < MinimumTimeout || timeout > MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        Process = process;
        Timeout = timeout;
    }

    /// <summary>Gets the exact launched process identity.</summary>
    public LaunchedProcessIdentity Process { get; }

    /// <summary>Gets the bounded total discovery timeout.</summary>
    public TimeSpan Timeout { get; }
}

/// <summary>Closed exact single-window selection outcomes.</summary>
public enum TopLevelWindowSelectionStatus
{
    /// <summary>Exactly one eligible window was found.</summary>
    Found = 0,

    /// <summary>No eligible exact-owner window was found.</summary>
    NotFound = 1,

    /// <summary>Multiple eligible exact-owner windows were found.</summary>
    Ambiguous = 2,
}

/// <summary>Result of exact single-window selection.</summary>
public sealed record TopLevelWindowSelectionResult(
    TopLevelWindowSelectionStatus Status,
    TopLevelWindowCandidate? Window);

/// <summary>Pure eligibility and exact ownership selection.</summary>
public static class TopLevelWindowSelector
{
    /// <summary>Selects exactly one safe top-level window or fails closed.</summary>
    public static TopLevelWindowSelectionResult Select(
        LaunchedProcessIdentity process,
        IEnumerable<TopLevelWindowCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(candidates);
        var eligible = candidates
            .Where(candidate =>
                candidate is not null &&
                candidate.ProcessId == process.ProcessId &&
                candidate.ProcessStartedAtUtc == process.ProcessStartedAtUtc &&
                candidate.IsVisible &&
                !candidate.HasOwner &&
                !candidate.IsToolWindow &&
                !candidate.IsCloaked)
            .Take(2)
            .ToArray();
        return eligible.Length switch
        {
            0 => new TopLevelWindowSelectionResult(TopLevelWindowSelectionStatus.NotFound, null),
            1 => new TopLevelWindowSelectionResult(TopLevelWindowSelectionStatus.Found, eligible[0]),
            _ => new TopLevelWindowSelectionResult(TopLevelWindowSelectionStatus.Ambiguous, null),
        };
    }
}

/// <summary>Validates opaque per-discovery window tokens.</summary>
public static partial class EphemeralWindowTokenPolicy
{
    /// <summary>Gets whether a value has the canonical token shape.</summary>
    public static bool Matches(string? value) =>
        value is not null && WindowTokenPattern().IsMatch(value);

    [GeneratedRegex(@"\Awnd_[0-9a-f]{32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex WindowTokenPattern();
}
