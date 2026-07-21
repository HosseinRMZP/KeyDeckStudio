using System.Collections.ObjectModel;
using System.Text;

namespace KeyDeckStudio.Identity;

/// <summary>Allowlisted private media draft categories.</summary>
public enum PrivateProcessedMediaCategory
{
    /// <summary>No category is selected.</summary>
    None = 0,
    /// <summary>Gaming media.</summary>
    Gaming = 1,
    /// <summary>Reaction media.</summary>
    Reaction = 2,
    /// <summary>Funny media.</summary>
    Funny = 3,
    /// <summary>Alert media.</summary>
    Alert = 4,
    /// <summary>Transition media.</summary>
    Transition = 5,
    /// <summary>Voice media.</summary>
    Voice = 6,
    /// <summary>Meme media.</summary>
    Meme = 7,
    /// <summary>Horror media.</summary>
    Horror = 8,
    /// <summary>Music media.</summary>
    Music = 9,
    /// <summary>Ambient media.</summary>
    Ambient = 10,
    /// <summary>Community media.</summary>
    Community = 11,
}

/// <summary>Owner declarations for the source of private draft media.</summary>
public enum PrivateProcessedMediaSourceDeclaration
{
    /// <summary>No source declaration was supplied.</summary>
    Unspecified = 0,
    /// <summary>The owner declares original authorship.</summary>
    OriginalWork = 1,
    /// <summary>The owner declares a third-party license or permission.</summary>
    LicensedThirdParty = 2,
    /// <summary>The owner declares verified public-domain material.</summary>
    PublicDomain = 3,
}

/// <summary>Owner-declared private draft license types.</summary>
public enum PrivateProcessedMediaLicenseType
{
    /// <summary>No license declaration was supplied.</summary>
    Unspecified = 0,
    /// <summary>The owner retains all applicable rights.</summary>
    AllRightsReserved = 1,
    /// <summary>Creative Commons Attribution.</summary>
    CreativeCommonsAttribution = 2,
    /// <summary>Creative Commons Attribution-ShareAlike.</summary>
    CreativeCommonsAttributionShareAlike = 3,
    /// <summary>A separate third-party license or permission applies.</summary>
    LicensedUse = 4,
    /// <summary>The material is declared public domain.</summary>
    PublicDomain = 5,
}

/// <summary>Bounded owner-editable fields separate from server processing facts.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Title">The normalized non-empty title.</param>
/// <param name="Description">The optional normalized plain-text description.</param>
/// <param name="Category">The allowlisted category.</param>
/// <param name="Tags">The distinct normalized tags.</param>
/// <param name="SourceDeclaration">The explicit owner source declaration.</param>
/// <param name="LicenseType">The compatible explicit owner license declaration.</param>
public sealed record PrivateProcessedMediaEditableMetadata(
    int Version,
    string Title,
    string? Description,
    PrivateProcessedMediaCategory Category,
    IReadOnlyList<string> Tags,
    PrivateProcessedMediaSourceDeclaration SourceDeclaration,
    PrivateProcessedMediaLicenseType LicenseType)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaEditableMetadata)} {{ Text = [REDACTED], Tags = [REDACTED], Category = {Category}, Source = {SourceDeclaration}, License = {LicenseType} }}";
}

/// <summary>An authenticated owner context for private draft metadata editing.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="CallerKind">Whether the caller is authenticated.</param>
/// <param name="AuthenticatedAccountId">The authenticated account ID, or null.</param>
public sealed record PrivateProcessedMediaMetadataOwnerContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaMetadataOwnerContext)} {{ CallerKind = {CallerKind}, Caller = [REDACTED] }}";
}

/// <summary>An owner-authenticated optimistic edit containing only editable metadata.</summary>
/// <param name="Version">The command version.</param>
/// <param name="AssetId">The target private draft asset ID.</param>
/// <param name="UserAccountId">The claimed owner ID.</param>
/// <param name="ExpectedDraftRevision">The exact optimistic draft revision.</param>
/// <param name="Metadata">Only the bounded owner-editable fields.</param>
/// <param name="UpdatedAt">The UTC requested update time.</param>
public sealed record UpdatePrivateProcessedMediaMetadataCommand(
    int Version,
    Guid AssetId,
    Guid UserAccountId,
    long ExpectedDraftRevision,
    PrivateProcessedMediaEditableMetadata Metadata,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(UpdatePrivateProcessedMediaMetadataCommand)} {{ Asset = [REDACTED], Owner = [REDACTED], Revision = {ExpectedDraftRevision}, Metadata = [REDACTED] }}";
}

/// <summary>A private asset draft and its optional owner-editable metadata.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="DraftState">The validated private processed-media draft state.</param>
/// <param name="Metadata">The latest snapshotted editable metadata, or null.</param>
public sealed record PrivateProcessedMediaMetadataState(
    int Version,
    PrivateProcessedMediaAssetDraftState DraftState,
    PrivateProcessedMediaEditableMetadata? Metadata)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaMetadataState)} {{ Draft = [REDACTED], Metadata = [REDACTED] }}";
}

internal enum PrivateProcessedMediaMetadataTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    DraftMissing = 3,
    NotOwner = 4,
    TargetMismatch = 5,
    RevisionConflict = 6,
    InvalidState = 7,
}

internal sealed record PrivateProcessedMediaMetadataTransitionResult(
    PrivateProcessedMediaMetadataTransitionStatus Status,
    PrivateProcessedMediaMetadataState? State);

internal static class PrivateProcessedMediaMetadataTransition
{
    public static PrivateProcessedMediaMetadataTransitionResult Update(
        PrivateProcessedMediaMetadataState state,
        PrivateProcessedMediaMetadataOwnerContext context,
        UpdatePrivateProcessedMediaMetadataCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(state);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(context);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(command);
        var draft = state.DraftState.Draft;
        if (draft is null)
        {
            return Result(PrivateProcessedMediaMetadataTransitionStatus.DraftMissing);
        }

        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != draft.UserAccountId ||
            command.UserAccountId != draft.UserAccountId)
        {
            return Result(PrivateProcessedMediaMetadataTransitionStatus.NotOwner);
        }

        if (command.AssetId != draft.AssetId)
        {
            return Result(PrivateProcessedMediaMetadataTransitionStatus.TargetMismatch);
        }

        var snapshot = PrivateProcessedMediaEditableMetadataContractValidator.Snapshot(command.Metadata);
        if (command.ExpectedDraftRevision + 1 == draft.Revision)
        {
            return MetadataEqual(state.Metadata, snapshot) && command.UpdatedAt == draft.UpdatedAt
                ? Result(PrivateProcessedMediaMetadataTransitionStatus.Replayed, state)
                : Result(PrivateProcessedMediaMetadataTransitionStatus.ReplayConflict);
        }

        if (command.ExpectedDraftRevision != draft.Revision)
        {
            return Result(PrivateProcessedMediaMetadataTransitionStatus.RevisionConflict);
        }

        if (draft.Visibility != KeyDeckStudio.Core.Future.ContentVisibility.Private ||
            draft.ModerationStatus != KeyDeckStudio.Core.Future.MediaModerationStatus.Pending ||
            command.UpdatedAt <= draft.UpdatedAt)
        {
            return Result(PrivateProcessedMediaMetadataTransitionStatus.InvalidState);
        }

        var updatedDraft = draft with
        {
            Revision = draft.Revision + 1,
            UpdatedAt = command.UpdatedAt,
        };
        var updated = state with
        {
            DraftState = state.DraftState with { Draft = updatedDraft },
            Metadata = snapshot,
        };
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(updated);
        return Result(PrivateProcessedMediaMetadataTransitionStatus.Applied, updated);
    }

    private static PrivateProcessedMediaMetadataTransitionResult Result(
        PrivateProcessedMediaMetadataTransitionStatus status,
        PrivateProcessedMediaMetadataState? state = null) =>
        new(status, state);

    private static bool MetadataEqual(
        PrivateProcessedMediaEditableMetadata? left,
        PrivateProcessedMediaEditableMetadata right) =>
        left is not null &&
        left.Version == right.Version &&
        left.Title == right.Title &&
        left.Description == right.Description &&
        left.Category == right.Category &&
        left.SourceDeclaration == right.SourceDeclaration &&
        left.LicenseType == right.LicenseType &&
        left.Tags.SequenceEqual(right.Tags, StringComparer.Ordinal);
}

/// <summary>Pure validation and snapshotting for owner-editable private media metadata.</summary>
public static class PrivateProcessedMediaEditableMetadataContractValidator
{
    private const int MaximumTitleLength = 100;
    private const int MaximumDescriptionLength = 1000;
    private const int MaximumTagCount = 8;
    private const int MaximumTagLength = 24;

    /// <summary>Validates bounded owner-editable metadata.</summary>
    /// <param name="value">The untrusted editable fields.</param>
    public static void Validate(PrivateProcessedMediaEditableMetadata value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidatePlainText(value.Title, MaximumTitleLength, allowLineFeed: false, nameof(value.Title));
        if (value.Description is not null)
        {
            ValidatePlainText(
                value.Description,
                MaximumDescriptionLength,
                allowLineFeed: true,
                nameof(value.Description));
        }

        if (!Enum.IsDefined(value.Category) || value.Category == PrivateProcessedMediaCategory.None ||
            !Enum.IsDefined(value.SourceDeclaration) ||
            value.SourceDeclaration == PrivateProcessedMediaSourceDeclaration.Unspecified ||
            !Enum.IsDefined(value.LicenseType) || value.LicenseType == PrivateProcessedMediaLicenseType.Unspecified ||
            !SourceAndLicenseMatch(value.SourceDeclaration, value.LicenseType))
        {
            throw new ArgumentException("Private media category, source or license is invalid.", nameof(value));
        }

        ArgumentNullException.ThrowIfNull(value.Tags);
        if (value.Tags.Count > MaximumTagCount ||
            value.Tags.Distinct(StringComparer.Ordinal).Count() != value.Tags.Count)
        {
            throw new ArgumentException("Private media tags are excessive or duplicated.", nameof(value));
        }

        foreach (var tag in value.Tags)
        {
            if (string.IsNullOrWhiteSpace(tag) ||
                tag.Length > MaximumTagLength ||
                tag != tag.Trim() ||
                tag != tag.Normalize(NormalizationForm.FormC) ||
                !string.Equals(tag, tag.ToLowerInvariant(), StringComparison.Ordinal) ||
                tag.Any(character => !char.IsLetterOrDigit(character) && character is not '-' and not '_'))
            {
                throw new ArgumentException("Private media tags must be normalized lowercase words.", nameof(value));
            }
        }
    }

    /// <summary>Validates an authenticated owner context.</summary>
    /// <param name="value">The untrusted context.</param>
    public static void Validate(PrivateProcessedMediaMetadataOwnerContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        var anonymousHasAccount =
            value.CallerKind == CreatorProfileViewerKind.Anonymous && value.AuthenticatedAccountId is not null;
        var authenticatedMissingAccount =
            value.CallerKind == CreatorProfileViewerKind.Authenticated &&
            (!value.AuthenticatedAccountId.HasValue || value.AuthenticatedAccountId == Guid.Empty);
        if (!Enum.IsDefined(value.CallerKind) || anonymousHasAccount || authenticatedMissingAccount)
        {
            throw new ArgumentException("Private media owner context is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an optimistic owner metadata update.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(UpdatePrivateProcessedMediaMetadataCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ExpectedDraftRevision < 1)
        {
            throw new ArgumentException("Expected draft revision must be positive.", nameof(value));
        }

        Validate(value.Metadata);
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
    }

    /// <summary>Validates private draft and optional editable metadata consistency.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateProcessedMediaMetadataState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateProcessedMediaAssetDraftContractValidator.Validate(value.DraftState);
        if (value.Metadata is null)
        {
            return;
        }

        var draft = value.DraftState.Draft;
        if (draft is null || draft.Revision < 2 || draft.UpdatedAt <= draft.CreatedAt)
        {
            throw new ArgumentException("Editable metadata requires an updated private draft revision.", nameof(value));
        }

        Validate(value.Metadata);
    }

    internal static PrivateProcessedMediaEditableMetadata Snapshot(
        PrivateProcessedMediaEditableMetadata value)
    {
        Validate(value);
        return value with
        {
            Tags = new ReadOnlyCollection<string>([.. value.Tags.Order(StringComparer.Ordinal)]),
        };
    }

    private static bool SourceAndLicenseMatch(
        PrivateProcessedMediaSourceDeclaration source,
        PrivateProcessedMediaLicenseType license) =>
        source switch
        {
            PrivateProcessedMediaSourceDeclaration.OriginalWork =>
                license is PrivateProcessedMediaLicenseType.AllRightsReserved or
                    PrivateProcessedMediaLicenseType.CreativeCommonsAttribution or
                    PrivateProcessedMediaLicenseType.CreativeCommonsAttributionShareAlike,
            PrivateProcessedMediaSourceDeclaration.LicensedThirdParty =>
                license == PrivateProcessedMediaLicenseType.LicensedUse,
            PrivateProcessedMediaSourceDeclaration.PublicDomain =>
                license == PrivateProcessedMediaLicenseType.PublicDomain,
            _ => false,
        };

    private static void ValidatePlainText(
        string value,
        int maximumLength,
        bool allowLineFeed,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > maximumLength ||
            value != value.Trim() ||
            value != value.Normalize(NormalizationForm.FormC) ||
            value.Any(character => char.IsControl(character) && (!allowLineFeed || character != '\n')))
        {
            throw new ArgumentException("Private media text is not normalized bounded plain text.", parameterName);
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported private-media-metadata version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}
