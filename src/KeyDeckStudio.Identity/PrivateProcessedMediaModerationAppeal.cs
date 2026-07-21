using System.Text;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>Private-media moderation appeal states.</summary>
public enum PrivateProcessedMediaModerationAppealStatus
{
    /// <summary>No valid appeal state.</summary>
    None = 0,
    /// <summary>The appeal is recorded but has not been reviewed.</summary>
    Pending = 1,
}

/// <summary>An exact-owner request to appeal one visible Rejected decision.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="RequestId">The opaque idempotency request ID.</param>
/// <param name="AssetId">The exact private asset ID.</param>
/// <param name="UserAccountId">The claimed exact owner account ID.</param>
/// <param name="ExpectedDraftRevision">The exact reviewed draft revision.</param>
/// <param name="ExpectedReasonCode">The exact visible rejection reason.</param>
/// <param name="ExpectedDecidedAt">The exact visible decision time.</param>
/// <param name="Statement">The bounded normalized plain-text owner statement.</param>
/// <param name="RequestedAt">The UTC owner request time.</param>
public sealed record RequestPrivateProcessedMediaModerationAppealCommand(
    int Version,
    Guid RequestId,
    Guid AssetId,
    Guid UserAccountId,
    long ExpectedDraftRevision,
    PrivateProcessedMediaModerationReasonCode ExpectedReasonCode,
    DateTimeOffset ExpectedDecidedAt,
    string Statement,
    DateTimeOffset RequestedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(RequestPrivateProcessedMediaModerationAppealCommand)} {{ Request = [REDACTED], Asset = [REDACTED], Owner = [REDACTED], Revision = {ExpectedDraftRevision}, Statement = [REDACTED] }}";
}

/// <summary>An immutable server-owned Pending appeal receipt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="AppealId">The opaque server-generated appeal ID.</param>
/// <param name="RequestId">The exact owner idempotency request ID.</param>
/// <param name="AssetId">The exact private asset ID.</param>
/// <param name="UserAccountId">The exact owner account ID.</param>
/// <param name="DraftRevision">The exact rejected draft revision.</param>
/// <param name="RejectionReasonCode">The exact rejected decision reason.</param>
/// <param name="DecisionDecidedAt">The exact rejected decision time.</param>
/// <param name="Statement">The snapshotted normalized owner statement.</param>
/// <param name="Status">The appeal status, which must begin Pending.</param>
/// <param name="RequestedAt">The exact owner request time.</param>
/// <param name="ReceivedAt">The UTC server receipt time.</param>
public sealed record PrivateProcessedMediaModerationAppealReceipt(
    int Version,
    Guid AppealId,
    Guid RequestId,
    Guid AssetId,
    Guid UserAccountId,
    long DraftRevision,
    PrivateProcessedMediaModerationReasonCode RejectionReasonCode,
    DateTimeOffset DecisionDecidedAt,
    string Statement,
    PrivateProcessedMediaModerationAppealStatus Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset ReceivedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationAppealReceipt)} {{ Appeal = [REDACTED], Request = [REDACTED], Asset = [REDACTED], Owner = [REDACTED], Revision = {DraftRevision}, Statement = [REDACTED], Status = {Status} }}";
}

/// <summary>A decided private-media state and its optional Pending appeal receipt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="DecisionState">The exact validated moderation decision state.</param>
/// <param name="Appeal">The immutable Pending appeal receipt, or null.</param>
public sealed record PrivateProcessedMediaModerationAppealState(
    int Version,
    PrivateProcessedMediaModerationDecisionState DecisionState,
    PrivateProcessedMediaModerationAppealReceipt? Appeal)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationAppealState)} {{ Decision = [REDACTED], Appeal = [REDACTED] }}";
}

internal enum PrivateProcessedMediaModerationAppealTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    DecisionMissing = 3,
    NotOwner = 4,
    NotAppealable = 5,
    TargetMismatch = 6,
    InvalidState = 7,
}

internal sealed record PrivateProcessedMediaModerationAppealTransitionResult(
    PrivateProcessedMediaModerationAppealTransitionStatus Status,
    PrivateProcessedMediaModerationAppealState? State);

internal static class PrivateProcessedMediaModerationAppealTransition
{
    public static PrivateProcessedMediaModerationAppealTransitionResult Request(
        PrivateProcessedMediaModerationAppealState state,
        PrivateProcessedMediaMetadataOwnerContext context,
        RequestPrivateProcessedMediaModerationAppealCommand command,
        PrivateProcessedMediaModerationAppealReceipt proposedReceipt)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(proposedReceipt);
        PrivateProcessedMediaModerationAppealContractValidator.Validate(state);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(context);
        PrivateProcessedMediaModerationAppealContractValidator.Validate(command);
        PrivateProcessedMediaModerationAppealContractValidator.Validate(proposedReceipt);

        var decision = state.DecisionState.Decision;
        if (decision is null)
        {
            return Result(PrivateProcessedMediaModerationAppealTransitionStatus.DecisionMissing);
        }

        var receipt = state.DecisionState.IntakeState.Receipt!;
        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != receipt.UserAccountId ||
            command.UserAccountId != receipt.UserAccountId)
        {
            return Result(PrivateProcessedMediaModerationAppealTransitionStatus.NotOwner);
        }

        if (decision.Outcome != MediaModerationStatus.Rejected)
        {
            return Result(PrivateProcessedMediaModerationAppealTransitionStatus.NotAppealable);
        }

        if (!PrivateProcessedMediaModerationAppealContractValidator.Matches(
                proposedReceipt,
                command,
                decision,
                receipt.UserAccountId))
        {
            return Result(PrivateProcessedMediaModerationAppealTransitionStatus.TargetMismatch);
        }

        if (command.RequestedAt <= decision.DecidedAt || proposedReceipt.ReceivedAt < command.RequestedAt)
        {
            return Result(PrivateProcessedMediaModerationAppealTransitionStatus.InvalidState);
        }

        if (state.Appeal is not null)
        {
            return state.Appeal == proposedReceipt
                ? Result(PrivateProcessedMediaModerationAppealTransitionStatus.Replayed, state)
                : Result(PrivateProcessedMediaModerationAppealTransitionStatus.ReplayConflict);
        }

        var updated = state with { Appeal = proposedReceipt };
        PrivateProcessedMediaModerationAppealContractValidator.Validate(updated);
        return Result(PrivateProcessedMediaModerationAppealTransitionStatus.Applied, updated);
    }

    private static PrivateProcessedMediaModerationAppealTransitionResult Result(
        PrivateProcessedMediaModerationAppealTransitionStatus status,
        PrivateProcessedMediaModerationAppealState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation for bounded exact-owner moderation appeals.</summary>
public static class PrivateProcessedMediaModerationAppealContractValidator
{
    private const int MaximumStatementLength = 1000;

    /// <summary>Validates an exact-owner appeal request.</summary>
    /// <param name="value">The untrusted owner request.</param>
    public static void Validate(RequestPrivateProcessedMediaModerationAppealCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.RequestId, nameof(value.RequestId));
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ExpectedDraftRevision < 2 || !Enum.IsDefined(value.ExpectedReasonCode) ||
            value.ExpectedReasonCode is PrivateProcessedMediaModerationReasonCode.None or
                PrivateProcessedMediaModerationReasonCode.PolicyCompliant)
        {
            throw new ArgumentException("Appeal decision binding is invalid.", nameof(value));
        }

        ValidateStatement(value.Statement, nameof(value.Statement));
        ValidateUtc(value.ExpectedDecidedAt, nameof(value.ExpectedDecidedAt));
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
    }

    /// <summary>Validates an immutable Pending appeal receipt.</summary>
    /// <param name="value">The untrusted receipt.</param>
    public static void Validate(PrivateProcessedMediaModerationAppealReceipt value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.AppealId, nameof(value.AppealId));
        ValidateId(value.RequestId, nameof(value.RequestId));
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.DraftRevision < 2 || !Enum.IsDefined(value.RejectionReasonCode) ||
            value.RejectionReasonCode is PrivateProcessedMediaModerationReasonCode.None or
                PrivateProcessedMediaModerationReasonCode.PolicyCompliant ||
            value.Status != PrivateProcessedMediaModerationAppealStatus.Pending)
        {
            throw new ArgumentException("Appeal receipt binding or status is invalid.", nameof(value));
        }

        ValidateStatement(value.Statement, nameof(value.Statement));
        ValidateUtc(value.DecisionDecidedAt, nameof(value.DecisionDecidedAt));
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
        ValidateUtc(value.ReceivedAt, nameof(value.ReceivedAt));
        if (value.ReceivedAt < value.RequestedAt)
        {
            throw new ArgumentException("Appeal receipt timeline is invalid.", nameof(value));
        }
    }

    /// <summary>Validates persisted appeal state against its exact Rejected decision.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateProcessedMediaModerationAppealState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(value.DecisionState);
        if (value.Appeal is null)
        {
            return;
        }

        Validate(value.Appeal);
        var decision = value.DecisionState.Decision;
        var intake = value.DecisionState.IntakeState.Receipt;
        if (decision is null || intake is null || decision.Outcome != MediaModerationStatus.Rejected ||
            value.Appeal.AssetId != decision.AssetId ||
            value.Appeal.UserAccountId != intake.UserAccountId ||
            value.Appeal.DraftRevision != decision.DraftRevision ||
            value.Appeal.RejectionReasonCode != decision.ReasonCode ||
            value.Appeal.DecisionDecidedAt != decision.DecidedAt ||
            value.Appeal.RequestedAt <= decision.DecidedAt)
        {
            throw new ArgumentException("Appeal receipt does not match its rejected decision.", nameof(value));
        }
    }

    internal static bool Matches(
        PrivateProcessedMediaModerationAppealReceipt receipt,
        RequestPrivateProcessedMediaModerationAppealCommand command,
        PrivateProcessedMediaModerationDecision decision,
        Guid ownerId) =>
        receipt.RequestId == command.RequestId &&
        receipt.AssetId == command.AssetId &&
        receipt.UserAccountId == command.UserAccountId &&
        receipt.DraftRevision == command.ExpectedDraftRevision &&
        receipt.RejectionReasonCode == command.ExpectedReasonCode &&
        receipt.DecisionDecidedAt == command.ExpectedDecidedAt &&
        receipt.Statement == command.Statement &&
        receipt.RequestedAt == command.RequestedAt &&
        receipt.AssetId == decision.AssetId &&
        receipt.UserAccountId == ownerId &&
        receipt.DraftRevision == decision.DraftRevision &&
        receipt.RejectionReasonCode == decision.ReasonCode &&
        receipt.DecisionDecidedAt == decision.DecidedAt;

    private static void ValidateStatement(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumStatementLength ||
            value != value.Trim() || value != value.Normalize(NormalizationForm.FormC) ||
            value.Any(character => char.IsControl(character) && character != '\n'))
        {
            throw new ArgumentException("Appeal statement must be bounded normalized plain text.", parameterName);
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported moderation-appeal version.");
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
