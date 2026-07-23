namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Resolves opaque user-selected local resource IDs without accepting provider-authored paths.</summary>
public interface IAutomationResourceResolver
{
    /// <summary>Resolves one opaque reference for the exact expected resource kind.</summary>
    Task<AutomationResourceResolution> ResolveAsync(
        string referenceId,
        AutomationResourceKind expectedKind,
        CancellationToken cancellationToken);
}

/// <summary>Closed local resource kinds accepted by the first compiler.</summary>
public enum AutomationResourceKind
{
    /// <summary>A reviewed local executable.</summary>
    Application = 0,

    /// <summary>A reviewed local audio file.</summary>
    Audio = 1,

    /// <summary>A reviewed controlled local video file.</summary>
    Video = 2,
}

/// <summary>Fail-closed resolution outcomes.</summary>
public enum AutomationResourceResolutionStatus
{
    /// <summary>The exact current local resource was found.</summary>
    Resolved = 0,

    /// <summary>The reference does not exist on this machine.</summary>
    NotFound = 1,

    /// <summary>The referenced resource changed since user review.</summary>
    Stale = 2,

    /// <summary>The reference exists but has another resource kind.</summary>
    TypeMismatch = 3,
}

/// <summary>Resolution data returned only by a trusted local adapter.</summary>
public sealed record AutomationResourceResolution(
    AutomationResourceResolutionStatus Status,
    AutomationResourceKind Kind,
    string? LocalPath = null);
