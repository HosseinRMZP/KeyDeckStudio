namespace KeyDeckStudio.Identity;

/// <summary>Server-owned optional-field disclosure preferences for one Creator Profile.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ShowCountry">Whether the country may appear in a public projection.</param>
/// <param name="ShowSocialLinks">Whether social links may appear in a public projection.</param>
/// <param name="Revision">The optimistic concurrency revision.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record CreatorProfileDisclosurePreferenceState(
    int Version,
    Guid UserAccountId,
    bool ShowCountry,
    bool ShowSocialLinks,
    long Revision,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileDisclosurePreferenceState)} {{ Preferences = [REDACTED] }}";
}

/// <summary>The authenticated caller context for a disclosure-preference mutation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="CallerKind">Whether the caller is authenticated.</param>
/// <param name="AuthenticatedAccountId">The authenticated account ID, or null for anonymous callers.</param>
public sealed record CreatorProfileDisclosureMutationContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileDisclosureMutationContext)} {{ CallerKind = {CallerKind}, Caller = [REDACTED] }}";
}

/// <summary>Creates private-by-default disclosure preferences for one account.</summary>
/// <param name="Version">The command version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ShowCountry">Whether country disclosure is explicitly enabled.</param>
/// <param name="ShowSocialLinks">Whether social-link disclosure is explicitly enabled.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
public sealed record CreateCreatorProfileDisclosurePreferencesCommand(
    int Version,
    Guid UserAccountId,
    bool ShowCountry,
    bool ShowSocialLinks,
    DateTimeOffset CreatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreateCreatorProfileDisclosurePreferencesCommand)} {{ Preferences = [REDACTED] }}";
}

/// <summary>Optimistically updates disclosure preferences owned by one account.</summary>
/// <param name="Version">The command version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact current revision.</param>
/// <param name="ShowCountry">Whether country disclosure is explicitly enabled.</param>
/// <param name="ShowSocialLinks">Whether social-link disclosure is explicitly enabled.</param>
/// <param name="UpdatedAt">The UTC update time.</param>
public sealed record UpdateCreatorProfileDisclosurePreferencesCommand(
    int Version,
    Guid UserAccountId,
    long ExpectedRevision,
    bool ShowCountry,
    bool ShowSocialLinks,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(UpdateCreatorProfileDisclosurePreferencesCommand)} {{ ExpectedRevision = {ExpectedRevision}, Preferences = [REDACTED] }}";
}

/// <summary>The generic outcome of an atomic disclosure-preference write.</summary>
public enum CreatorProfileDisclosureWriteStatus
{
    /// <summary>Preferences were created.</summary>
    Created = 0,
    /// <summary>Preferences were updated.</summary>
    Updated = 1,
    /// <summary>Preferences already exist.</summary>
    AlreadyExists = 2,
    /// <summary>The expected revision is stale.</summary>
    RevisionConflict = 3,
    /// <summary>No preferences exist for the account.</summary>
    NotFound = 4,
    /// <summary>The caller is anonymous or does not own the preferences.</summary>
    NotAuthorized = 5,
}

/// <summary>An atomic disclosure-preference write result.</summary>
/// <param name="Status">The generic write status.</param>
/// <param name="Preferences">The created or updated state only on success.</param>
public sealed record CreatorProfileDisclosureWriteResult(
    CreatorProfileDisclosureWriteStatus Status,
    CreatorProfileDisclosurePreferenceState? Preferences);

/// <summary>Atomic repository boundary for server-owned Creator Profile disclosure preferences.</summary>
public interface ICreatorProfileDisclosurePreferenceRepository
{
    /// <summary>Finds preferences by owning account ID.</summary>
    /// <param name="userAccountId">The owning account ID.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored preferences, if present.</returns>
    ValueTask<CreatorProfileDisclosurePreferenceState?> FindByAccountAsync(
        Guid userAccountId,
        CancellationToken cancellationToken);

    /// <summary>Atomically creates owner-authenticated preferences.</summary>
    /// <param name="context">The authenticated caller context.</param>
    /// <param name="command">The validated create command.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic write result.</returns>
    ValueTask<CreatorProfileDisclosureWriteResult> CreateAsync(
        CreatorProfileDisclosureMutationContext context,
        CreateCreatorProfileDisclosurePreferencesCommand command,
        CancellationToken cancellationToken);

    /// <summary>Atomically updates owner-authenticated preferences.</summary>
    /// <param name="context">The authenticated caller context.</param>
    /// <param name="command">The validated optimistic update.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic write result.</returns>
    ValueTask<CreatorProfileDisclosureWriteResult> UpdateAsync(
        CreatorProfileDisclosureMutationContext context,
        UpdateCreatorProfileDisclosurePreferencesCommand command,
        CancellationToken cancellationToken);
}

/// <summary>Pure validation for disclosure-preference contracts.</summary>
public static class CreatorProfileDisclosureContractValidator
{
    /// <summary>Validates a stored preference state.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(CreatorProfileDisclosurePreferenceState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.Revision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Revision must be positive.");
        }

        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        if (value.UpdatedAt < value.CreatedAt)
        {
            throw new ArgumentException("Preference timestamps are inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates a mutation caller context.</summary>
    /// <param name="value">The untrusted caller context.</param>
    public static void Validate(CreatorProfileDisclosureMutationContext value)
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
            throw new ArgumentException("Disclosure mutation context is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates a create command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CreateCreatorProfileDisclosurePreferencesCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
    }

    /// <summary>Validates an optimistic update command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(UpdateCreatorProfileDisclosurePreferencesCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ExpectedRevision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Expected revision must be positive.");
        }

        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported disclosure contract version.");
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
