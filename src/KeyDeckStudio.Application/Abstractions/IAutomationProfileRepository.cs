using KeyDeckStudio.Core.Automation;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>Owns validated local automation profiles, layers, and active selection.</summary>
public interface IAutomationProfileRepository
{
    /// <summary>Gets all bounded local profile snapshots and the selected profile identifier.</summary>
    Task<AutomationProfileCatalog> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Creates and selects a profile containing one enabled default layer.</summary>
    Task<AutomationProfileWriteResult> CreateProfileAsync(string name, CancellationToken cancellationToken);

    /// <summary>Renames one profile using optimistic concurrency.</summary>
    Task<AutomationProfileWriteResult> RenameProfileAsync(
        Guid profileId, string name, long expectedRevision, CancellationToken cancellationToken);

    /// <summary>Deletes a non-final profile and selects a deterministic fallback when needed.</summary>
    Task<AutomationProfileWriteResult> DeleteProfileAsync(
        Guid profileId, long expectedRevision, CancellationToken cancellationToken);

    /// <summary>Selects a known profile using its current revision.</summary>
    Task<AutomationProfileWriteResult> SelectProfileAsync(
        Guid profileId, long expectedRevision, CancellationToken cancellationToken);

    /// <summary>Adds an empty enabled layer.</summary>
    Task<AutomationProfileWriteResult> CreateLayerAsync(
        Guid profileId, string name, long expectedRevision, CancellationToken cancellationToken);

    /// <summary>Renames one layer.</summary>
    Task<AutomationProfileWriteResult> RenameLayerAsync(
        Guid profileId, Guid layerId, string name, long expectedRevision, CancellationToken cancellationToken);

    /// <summary>Deletes a non-default layer.</summary>
    Task<AutomationProfileWriteResult> DeleteLayerAsync(
        Guid profileId, Guid layerId, long expectedRevision, CancellationToken cancellationToken);

    /// <summary>Atomically changes the active layer.</summary>
    Task<AutomationProfileWriteResult> SwitchLayerAsync(
        Guid profileId, Guid layerId, long expectedRevision, CancellationToken cancellationToken);
}

/// <summary>Bounded local profile collection.</summary>
public sealed record AutomationProfileCatalog(
    IReadOnlyList<AutomationProfile> Profiles,
    Guid SelectedProfileId);

/// <summary>Stable repository mutation outcome.</summary>
public enum AutomationProfileWriteStatus
{
    /// <summary>The mutation committed.</summary>
    Succeeded = 0,
    /// <summary>The target profile or layer was not found.</summary>
    NotFound = 1,
    /// <summary>The expected revision did not match.</summary>
    RevisionConflict = 2,
    /// <summary>The requested name conflicts without regard to case.</summary>
    NameConflict = 3,
    /// <summary>The final profile cannot be deleted.</summary>
    LastProfileProtected = 4,
    /// <summary>The default layer cannot be deleted.</summary>
    DefaultLayerProtected = 5,
    /// <summary>The final layer cannot be deleted.</summary>
    LastLayerProtected = 6,
    /// <summary>A disabled layer cannot become active.</summary>
    DisabledLayer = 7,
    /// <summary>A bounded profile or layer limit was reached.</summary>
    LimitExceeded = 8,
    /// <summary>The request or stored state was invalid.</summary>
    Invalid = 9,
}

/// <summary>Returns the mutation status and latest consistent collection.</summary>
public sealed record AutomationProfileWriteResult(
    AutomationProfileWriteStatus Status,
    AutomationProfileCatalog Catalog);
