namespace KeyDeckStudio.Identity;

/// <summary>Coarse resumable stages of a future server-owned account-deletion workflow.</summary>
public enum AccountDeletionStage
{
    /// <summary>All sessions must be revoked before any cleanup planning.</summary>
    SessionRevocationRequired = 0,
    /// <summary>A retention and public-content decision must be recorded.</summary>
    RetentionDecisionRequired = 1,
    /// <summary>Explicit decisions permit future destructive cleanup.</summary>
    CleanupReady = 2,
    /// <summary>A legal hold prevents destructive cleanup.</summary>
    RetentionBlocked = 3,
    /// <summary>The future destructive workflow completed.</summary>
    Completed = 4,
    /// <summary>The owner cancelled before the destructive boundary.</summary>
    Cancelled = 5,
}

/// <summary>Explicit disposition for public content during future account deletion.</summary>
public enum AccountDeletionPublicContentDisposition
{
    /// <summary>Delete eligible public content under the future retention policy.</summary>
    DeleteEligible = 0,
    /// <summary>Remove account attribution while retaining eligible public content.</summary>
    Anonymize = 1,
    /// <summary>Retain public content under an explicit policy or legal requirement.</summary>
    Retain = 2,
}

/// <summary>An authenticated owner context for account-deletion request or cancellation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="CallerKind">Whether the caller is authenticated.</param>
/// <param name="AuthenticatedAccountId">The authenticated account ID, or null when anonymous.</param>
public sealed record AccountDeletionOwnerContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccountDeletionOwnerContext)} {{ CallerKind = {CallerKind}, Caller = [REDACTED] }}";
}

/// <summary>An owner-authenticated request to begin a future account-deletion workflow.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The unique idempotency and workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="AuthenticatedAt">The UTC time of recent authentication.</param>
/// <param name="RequestedAt">The UTC request time.</param>
public sealed record RequestAccountDeletionCommand(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset RequestedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(RequestAccountDeletionCommand)} {{ Workflow = [REDACTED], Owner = [REDACTED] }}";
}

/// <summary>A server-owned receipt proving that account sessions were revoked.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="SecurityVersion">The incremented session-invalidation version.</param>
/// <param name="RevokedAt">The UTC revocation time.</param>
public sealed record AccountDeletionSessionRevocationReceipt(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    long SecurityVersion,
    DateTimeOffset RevokedAt);

/// <summary>An explicit server-owned retention assessment for account deletion.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="LegalHoldApplies">Whether a legal hold blocks destructive cleanup.</param>
/// <param name="PublicContentDisposition">The explicit public-content treatment.</param>
/// <param name="RetainModerationEvidence">Whether moderation evidence must be retained.</param>
/// <param name="DecidedAt">The UTC decision time.</param>
public sealed record AccountDeletionRetentionDecision(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    bool LegalHoldApplies,
    AccountDeletionPublicContentDisposition PublicContentDisposition,
    bool RetainModerationEvidence,
    DateTimeOffset DecidedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccountDeletionRetentionDecision)} {{ Decision = [REDACTED] }}";
}

/// <summary>An owner-authenticated cancellation before destructive cleanup begins.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="AuthenticatedAt">The UTC time of recent authentication.</param>
/// <param name="CancelledAt">The UTC cancellation time.</param>
public sealed record CancelAccountDeletionCommand(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset CancelledAt);

/// <summary>A server-owned completion record after future destructive work succeeds.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="CompletedAt">The UTC completion time.</param>
public sealed record CompleteAccountDeletionCommand(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    DateTimeOffset CompletedAt);

/// <summary>Durable resumable state for one future account-deletion workflow.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The opaque workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="Stage">The current coarse stage.</param>
/// <param name="RequiredAccountStatus">The account status that future persistence must apply atomically.</param>
/// <param name="RevokedSecurityVersion">The recorded session-invalidation version, if acknowledged.</param>
/// <param name="RetentionDecision">The explicit retention decision, if recorded.</param>
/// <param name="Revision">The optimistic workflow revision.</param>
/// <param name="RequestedAt">The UTC initial request time.</param>
/// <param name="UpdatedAt">The UTC last-transition time.</param>
public sealed record AccountDeletionWorkflowState(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    AccountDeletionStage Stage,
    UserAccountStatus RequiredAccountStatus,
    long? RevokedSecurityVersion,
    AccountDeletionRetentionDecision? RetentionDecision,
    long Revision,
    DateTimeOffset RequestedAt,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccountDeletionWorkflowState)} {{ Stage = {Stage}, Revision = {Revision}, Workflow = [REDACTED], Owner = [REDACTED] }}";
}

/// <summary>Pure validation for future account-deletion workflow contracts.</summary>
public static class AccountDeletionContractValidator
{
    /// <summary>Validates an owner context.</summary>
    /// <param name="value">The untrusted context.</param>
    public static void Validate(AccountDeletionOwnerContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        var anonymousHasAccount =
            value.CallerKind == CreatorProfileViewerKind.Anonymous && value.AuthenticatedAccountId is not null;
        var authenticatedMissingAccount =
            value.CallerKind == CreatorProfileViewerKind.Authenticated &&
            (!value.AuthenticatedAccountId.HasValue || value.AuthenticatedAccountId.Value == Guid.Empty);
        if (!Enum.IsDefined(value.CallerKind) || anonymousHasAccount || authenticatedMissingAccount)
        {
            throw new ArgumentException("Account-deletion owner context is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an initial deletion request.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(RequestAccountDeletionCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateAuthenticationTimeline(value.AuthenticatedAt, value.RequestedAt);
    }

    /// <summary>Validates a session-revocation receipt.</summary>
    /// <param name="value">The untrusted receipt.</param>
    public static void Validate(AccountDeletionSessionRevocationReceipt value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        if (value.SecurityVersion < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Security version must be positive after revocation.");
        }

        ValidateUtc(value.RevokedAt, nameof(value.RevokedAt));
    }

    /// <summary>Validates an explicit retention decision.</summary>
    /// <param name="value">The untrusted decision.</param>
    public static void Validate(AccountDeletionRetentionDecision value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        if (!Enum.IsDefined(value.PublicContentDisposition))
        {
            throw new ArgumentException("Public-content disposition is unsupported.", nameof(value));
        }

        ValidateUtc(value.DecidedAt, nameof(value.DecidedAt));
    }

    /// <summary>Validates an owner cancellation.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CancelAccountDeletionCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        ValidateAuthenticationTimeline(value.AuthenticatedAt, value.CancelledAt);
    }

    /// <summary>Validates a completion command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CompleteAccountDeletionCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        ValidateUtc(value.CompletedAt, nameof(value.CompletedAt));
    }

    /// <summary>Validates durable workflow state and cross-field invariants.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(AccountDeletionWorkflowState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.Revision);
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        if (value.UpdatedAt < value.RequestedAt || !Enum.IsDefined(value.Stage))
        {
            throw new ArgumentException("Account-deletion workflow timeline or stage is invalid.", nameof(value));
        }

        var hasRevocation = value.RevokedSecurityVersion is > 0;
        var hasDecision = value.RetentionDecision is not null;
        if (hasDecision)
        {
            Validate(value.RetentionDecision!);
            if (value.RetentionDecision!.WorkflowId != value.WorkflowId ||
                value.RetentionDecision.UserAccountId != value.UserAccountId ||
                value.RetentionDecision.ExpectedRevision + 1 > value.Revision)
            {
                throw new ArgumentException("Retention decision does not belong to this workflow revision.", nameof(value));
            }
        }

        var valid = value.Stage switch
        {
            AccountDeletionStage.SessionRevocationRequired =>
                value.RequiredAccountStatus == UserAccountStatus.DeletionPending && !hasRevocation && !hasDecision,
            AccountDeletionStage.RetentionDecisionRequired =>
                value.RequiredAccountStatus == UserAccountStatus.DeletionPending && hasRevocation && !hasDecision,
            AccountDeletionStage.CleanupReady =>
                value.RequiredAccountStatus == UserAccountStatus.DeletionPending && hasRevocation && hasDecision &&
                !value.RetentionDecision!.LegalHoldApplies,
            AccountDeletionStage.RetentionBlocked =>
                value.RequiredAccountStatus == UserAccountStatus.DeletionPending && hasRevocation && hasDecision &&
                value.RetentionDecision!.LegalHoldApplies,
            AccountDeletionStage.Completed =>
                value.RequiredAccountStatus == UserAccountStatus.Deleted && hasRevocation && hasDecision &&
                !value.RetentionDecision!.LegalHoldApplies,
            AccountDeletionStage.Cancelled => value.RequiredAccountStatus == UserAccountStatus.Active,
            _ => false,
        };
        if (!valid)
        {
            throw new ArgumentException("Account-deletion workflow state is inconsistent.", nameof(value));
        }
    }

    private static void ValidateAuthenticationTimeline(DateTimeOffset authenticatedAt, DateTimeOffset requestedAt)
    {
        ValidateUtc(authenticatedAt, nameof(authenticatedAt));
        ValidateUtc(requestedAt, nameof(requestedAt));
        if (authenticatedAt > requestedAt ||
            requestedAt - authenticatedAt > AccountSessionContractValidator.RecentAuthenticationWindow)
        {
            throw new ArgumentException("Recent authentication is required for account deletion.", nameof(authenticatedAt));
        }
    }

    private static void ValidateCommon(int version, Guid workflowId, Guid accountId)
    {
        ValidateVersion(version);
        ValidateId(workflowId, nameof(workflowId));
        ValidateId(accountId, nameof(accountId));
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported account-deletion contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateRevision(long revision)
    {
        if (revision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(revision), "Revision must be positive.");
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
