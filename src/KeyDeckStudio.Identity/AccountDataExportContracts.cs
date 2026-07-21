using System.Collections.ObjectModel;

namespace KeyDeckStudio.Identity;

/// <summary>Allowlisted owner data categories eligible for a future account export.</summary>
public enum AccountDataExportCategory
{
    /// <summary>Account lifecycle and creation metadata.</summary>
    AccountMetadata = 0,
    /// <summary>Provider names and link timestamps without provider subjects or credentials.</summary>
    LinkedIdentityMetadata = 1,
    /// <summary>The owner's Creator Profile fields and opaque asset references.</summary>
    CreatorProfile = 2,
    /// <summary>The owner's optional-field disclosure choices.</summary>
    DisclosurePreferences = 3,
    /// <summary>The owner's Community content metadata, excluding media bytes.</summary>
    CommunityContentMetadata = 4,
    /// <summary>The owner's collection metadata and item references.</summary>
    Collections = 5,
    /// <summary>The owner's future social-interaction records.</summary>
    SocialInteractions = 6,
}

/// <summary>Categories that every future account export must explicitly exclude.</summary>
public enum AccountDataExportExcludedCategory
{
    /// <summary>Passwords, authorization codes and presented credentials.</summary>
    CredentialMaterial = 0,
    /// <summary>Refresh-token, state, nonce and authorization-code hashes.</summary>
    TokenHashes = 1,
    /// <summary>Application, provider and signing secrets.</summary>
    Secrets = 2,
    /// <summary>Internal rate-limit, fraud and abuse-detection signals.</summary>
    InternalAbuseSignals = 3,
    /// <summary>Private or attributable data belonging to another user.</summary>
    OtherUsersData = 4,
}

/// <summary>Coarse resumable stages of a future account-data export workflow.</summary>
public enum AccountDataExportStage
{
    /// <summary>The owner request is awaiting a bounded manifest.</summary>
    Requested = 0,
    /// <summary>An allowlisted manifest is recorded for future collection.</summary>
    ManifestRecorded = 1,
    /// <summary>The future export workflow completed.</summary>
    Completed = 2,
    /// <summary>The owner cancelled the workflow.</summary>
    Cancelled = 3,
    /// <summary>The workflow expired before completion.</summary>
    Expired = 4,
}

/// <summary>An authenticated owner context for account-export request or cancellation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="CallerKind">Whether the caller is authenticated.</param>
/// <param name="AuthenticatedAccountId">The authenticated account ID, or null when anonymous.</param>
public sealed record AccountDataExportOwnerContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccountDataExportOwnerContext)} {{ CallerKind = {CallerKind}, Caller = [REDACTED] }}";
}

/// <summary>An owner-authenticated request for a bounded future account export.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The unique idempotency and workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="AuthenticatedAt">The UTC time of recent authentication.</param>
/// <param name="RequestedAt">The UTC request time.</param>
/// <param name="ExpiresAt">The UTC workflow expiry.</param>
public sealed record RequestAccountDataExportCommand(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset RequestedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(RequestAccountDataExportCommand)} {{ Workflow = [REDACTED], Owner = [REDACTED] }}";
}

/// <summary>A bounded allowlisted plan for a future account export.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="IncludedCategories">The distinct owner-data categories to collect.</param>
/// <param name="ExcludedCategories">Every mandatory prohibited category.</param>
/// <param name="CreatedAt">The UTC manifest creation time.</param>
public sealed record AccountDataExportManifest(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    IReadOnlyList<AccountDataExportCategory> IncludedCategories,
    IReadOnlyList<AccountDataExportExcludedCategory> ExcludedCategories,
    DateTimeOffset CreatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccountDataExportManifest)} {{ Categories = [REDACTED], Owner = [REDACTED] }}";
}

/// <summary>An owner-authenticated cancellation before export completion.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="AuthenticatedAt">The UTC time of recent authentication.</param>
/// <param name="CancelledAt">The UTC cancellation time.</param>
public sealed record CancelAccountDataExportCommand(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset CancelledAt);

/// <summary>A server-owned terminal receipt containing no path, URL or credential.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact workflow revision.</param>
/// <param name="CompletedAt">The UTC completion time.</param>
public sealed record CompleteAccountDataExportCommand(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    long ExpectedRevision,
    DateTimeOffset CompletedAt);

/// <summary>Durable resumable state for one future account-data export.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="WorkflowId">The opaque workflow ID.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="Stage">The current coarse stage.</param>
/// <param name="Manifest">The snapshotted allowlist, if recorded.</param>
/// <param name="Revision">The optimistic workflow revision.</param>
/// <param name="RequestedAt">The UTC initial request time.</param>
/// <param name="UpdatedAt">The UTC last-transition time.</param>
/// <param name="ExpiresAt">The UTC workflow expiry.</param>
public sealed record AccountDataExportWorkflowState(
    int Version,
    Guid WorkflowId,
    Guid UserAccountId,
    AccountDataExportStage Stage,
    AccountDataExportManifest? Manifest,
    long Revision,
    DateTimeOffset RequestedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AccountDataExportWorkflowState)} {{ Stage = {Stage}, Revision = {Revision}, Workflow = [REDACTED], Owner = [REDACTED] }}";
}

/// <summary>Pure validation and snapshot helpers for account-data export contracts.</summary>
public static class AccountDataExportContractValidator
{
    /// <summary>The maximum lifetime of one export workflow.</summary>
    public static readonly TimeSpan MaximumWorkflowLifetime = TimeSpan.FromHours(24);

    /// <summary>Validates an owner context.</summary>
    /// <param name="value">The untrusted context.</param>
    public static void Validate(AccountDataExportOwnerContext value)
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
            throw new ArgumentException("Account-export owner context is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an export request.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(RequestAccountDataExportCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateAuthenticationTimeline(value.AuthenticatedAt, value.RequestedAt);
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.ExpiresAt <= value.RequestedAt ||
            value.ExpiresAt - value.RequestedAt > MaximumWorkflowLifetime)
        {
            throw new ArgumentException("Account-export expiry must be within the supported lifetime.", nameof(value));
        }
    }

    /// <summary>Validates a bounded allowlisted manifest.</summary>
    /// <param name="value">The untrusted manifest.</param>
    public static void Validate(AccountDataExportManifest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        ArgumentNullException.ThrowIfNull(value.IncludedCategories);
        ArgumentNullException.ThrowIfNull(value.ExcludedCategories);
        var allowed = Enum.GetValues<AccountDataExportCategory>();
        var mandatoryExclusions = Enum.GetValues<AccountDataExportExcludedCategory>();
        if (value.IncludedCategories.Count is < 1 or > 16 ||
            value.IncludedCategories.Distinct().Count() != value.IncludedCategories.Count ||
            value.IncludedCategories.Any(category => !allowed.Contains(category)) ||
            value.ExcludedCategories.Count != mandatoryExclusions.Length ||
            value.ExcludedCategories.Distinct().Count() != value.ExcludedCategories.Count ||
            mandatoryExclusions.Any(category => !value.ExcludedCategories.Contains(category)))
        {
            throw new ArgumentException("Account-export manifest categories are not a valid allowlist.", nameof(value));
        }

        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
    }

    /// <summary>Validates a cancellation command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CancelAccountDataExportCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        ValidateAuthenticationTimeline(value.AuthenticatedAt, value.CancelledAt);
    }

    /// <summary>Validates a completion command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CompleteAccountDataExportCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.ExpectedRevision);
        ValidateUtc(value.CompletedAt, nameof(value.CompletedAt));
    }

    /// <summary>Validates durable workflow state and cross-field invariants.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(AccountDataExportWorkflowState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateCommon(value.Version, value.WorkflowId, value.UserAccountId);
        ValidateRevision(value.Revision);
        ValidateUtc(value.RequestedAt, nameof(value.RequestedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.UpdatedAt < value.RequestedAt ||
            value.ExpiresAt <= value.RequestedAt ||
            value.ExpiresAt - value.RequestedAt > MaximumWorkflowLifetime ||
            !Enum.IsDefined(value.Stage))
        {
            throw new ArgumentException("Account-export workflow timeline or stage is invalid.", nameof(value));
        }

        if (value.Manifest is not null)
        {
            Validate(value.Manifest);
            if (value.Manifest.WorkflowId != value.WorkflowId ||
                value.Manifest.UserAccountId != value.UserAccountId ||
                value.Manifest.ExpectedRevision + 1 > value.Revision)
            {
                throw new ArgumentException("Manifest does not belong to this workflow revision.", nameof(value));
            }
        }

        var valid = value.Stage switch
        {
            AccountDataExportStage.Requested => value.Manifest is null,
            AccountDataExportStage.ManifestRecorded or AccountDataExportStage.Completed => value.Manifest is not null,
            AccountDataExportStage.Cancelled or AccountDataExportStage.Expired => true,
            _ => false,
        };
        if (!valid)
        {
            throw new ArgumentException("Account-export workflow state is inconsistent.", nameof(value));
        }
    }

    internal static AccountDataExportManifest Snapshot(AccountDataExportManifest value)
    {
        Validate(value);
        return value with
        {
            IncludedCategories = new ReadOnlyCollection<AccountDataExportCategory>([.. value.IncludedCategories]),
            ExcludedCategories = new ReadOnlyCollection<AccountDataExportExcludedCategory>([.. value.ExcludedCategories]),
        };
    }

    private static void ValidateAuthenticationTimeline(DateTimeOffset authenticatedAt, DateTimeOffset requestedAt)
    {
        ValidateUtc(authenticatedAt, nameof(authenticatedAt));
        ValidateUtc(requestedAt, nameof(requestedAt));
        if (authenticatedAt > requestedAt ||
            requestedAt - authenticatedAt > AccountSessionContractValidator.RecentAuthenticationWindow)
        {
            throw new ArgumentException("Recent authentication is required for account export.", nameof(authenticatedAt));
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
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported account-export contract version.");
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
