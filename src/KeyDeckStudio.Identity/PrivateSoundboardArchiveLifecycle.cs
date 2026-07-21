namespace KeyDeckStudio.Identity;

/// <summary>The private Soundboard owner lifecycle state.</summary>
public enum PrivateSoundboardLifecycleStatus
{
    /// <summary>The private draft may be edited and projected to its owner.</summary>
    Active = 0,
    /// <summary>The private draft is retained but unavailable for editing or projection.</summary>
    Archived = 1,
}

/// <summary>An exact-owner optimistic private Soundboard lifecycle request.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="RequestId">The opaque idempotency request ID.</param>
/// <param name="CollectionId">The exact target collection ID.</param>
/// <param name="UserAccountId">The claimed exact owner ID.</param>
/// <param name="ExpectedRevision">The exact current collection revision.</param>
/// <param name="TargetStatus">The requested Active or Archived state.</param>
/// <param name="RequestedAt">The UTC requested transition time.</param>
public sealed record ChangePrivateSoundboardLifecycleCommand(
    int Version,
    Guid RequestId,
    Guid CollectionId,
    Guid UserAccountId,
    long ExpectedRevision,
    PrivateSoundboardLifecycleStatus TargetStatus,
    DateTimeOffset RequestedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ChangePrivateSoundboardLifecycleCommand)} {{ Request = [REDACTED], Collection = [REDACTED], Owner = [REDACTED], ExpectedRevision = {ExpectedRevision}, Target = {TargetStatus} }}";
}

internal enum PrivateSoundboardLifecycleTransitionStatus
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

internal sealed record PrivateSoundboardLifecycleTransitionResult(
    PrivateSoundboardLifecycleTransitionStatus Status,
    PrivateSoundboardCollectionDraftState? State);

internal static class PrivateSoundboardLifecycleTransition
{
    public static PrivateSoundboardLifecycleTransitionResult Change(
        PrivateSoundboardCollectionDraftState state,
        PrivateSoundboardOwnerContext context,
        ChangePrivateSoundboardLifecycleCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);
        PrivateSoundboardCollectionDraftContractValidator.Validate(state);
        PrivateSoundboardCollectionDraftContractValidator.Validate(context);
        Validate(command);
        var draft = state.Draft;
        if (draft is null)
        {
            return Result(PrivateSoundboardLifecycleTransitionStatus.DraftMissing);
        }

        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != draft.UserAccountId ||
            command.UserAccountId != draft.UserAccountId)
        {
            return Result(PrivateSoundboardLifecycleTransitionStatus.NotOwner);
        }

        if (command.CollectionId != draft.CollectionId)
        {
            return Result(PrivateSoundboardLifecycleTransitionStatus.TargetMismatch);
        }

        if (command.RequestId == draft.LastLifecycleRequestId)
        {
            return command.ExpectedRevision == draft.Revision - 1 &&
                command.TargetStatus == draft.LifecycleStatus &&
                command.RequestedAt == draft.UpdatedAt
                ? Result(PrivateSoundboardLifecycleTransitionStatus.Replayed, state)
                : Result(PrivateSoundboardLifecycleTransitionStatus.ReplayConflict);
        }

        if (command.ExpectedRevision != draft.Revision)
        {
            return Result(PrivateSoundboardLifecycleTransitionStatus.RevisionConflict);
        }

        if (command.TargetStatus == draft.LifecycleStatus || command.RequestedAt <= draft.UpdatedAt)
        {
            return Result(PrivateSoundboardLifecycleTransitionStatus.InvalidState);
        }

        var updated = draft with
        {
            LifecycleStatus = command.TargetStatus,
            LastLifecycleRequestId = command.RequestId,
            ArchivedAt = command.TargetStatus == PrivateSoundboardLifecycleStatus.Archived
                ? command.RequestedAt
                : null,
            Revision = draft.Revision + 1,
            UpdatedAt = command.RequestedAt,
        };
        var updatedState = state with { Draft = updated };
        PrivateSoundboardCollectionDraftContractValidator.Validate(updatedState);
        return Result(PrivateSoundboardLifecycleTransitionStatus.Applied, updatedState);
    }

    private static void Validate(ChangePrivateSoundboardLifecycleCommand value)
    {
        if (value.Version != IdentityContractValidator.CurrentVersion ||
            value.RequestId == Guid.Empty || value.CollectionId == Guid.Empty ||
            value.UserAccountId == Guid.Empty || value.ExpectedRevision < 1 ||
            !Enum.IsDefined(value.TargetStatus) || value.RequestedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Private Soundboard lifecycle request is invalid.", nameof(value));
        }
    }

    private static PrivateSoundboardLifecycleTransitionResult Result(
        PrivateSoundboardLifecycleTransitionStatus status,
        PrivateSoundboardCollectionDraftState? state = null) =>
        new(status, state);
}
