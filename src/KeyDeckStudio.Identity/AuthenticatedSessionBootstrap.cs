namespace KeyDeckStudio.Identity;

/// <summary>Exact authenticated account snapshot used to start one future session.</summary>
internal sealed record AuthenticatedSessionBootstrapRequest(
    int Version,
    UserAccount Account,
    DateTimeOffset AuthenticatedAt);

/// <summary>
/// Opaque IDs and already-hashed refresh metadata supplied by a future secure
/// credential issuer. This contract never carries the refresh credential.
/// </summary>
internal sealed record AuthenticatedSessionBootstrapMaterial(
    int Version,
    Guid SessionId,
    Guid TokenFamilyId,
    Guid RefreshTokenRecordId,
    string RefreshTokenHash,
    DateTimeOffset SessionExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt)
{
    public override string ToString() =>
        $"{nameof(AuthenticatedSessionBootstrapMaterial)} {{ " +
        "SessionId = [REDACTED], TokenFamilyId = [REDACTED], " +
        "RefreshTokenRecordId = [REDACTED], RefreshTokenHash = [REDACTED], " +
        $"SessionExpiresAt = {SessionExpiresAt:O}, " +
        $"RefreshTokenExpiresAt = {RefreshTokenExpiresAt:O} }}";
}

/// <summary>Creates fresh opaque IDs and pre-hashed refresh metadata.</summary>
internal interface IAuthenticatedSessionBootstrapMaterialSource
{
    ValueTask<AuthenticatedSessionBootstrapMaterial?> CreateAsync(
        Guid userAccountId,
        DateTimeOffset authenticatedAt,
        CancellationToken cancellationToken);
}

/// <summary>Atomic account-snapshot, session and refresh-record write request.</summary>
internal sealed record AuthenticatedSessionBootstrapCommand(
    int Version,
    UserAccount ExpectedAccount,
    UserSession ProposedSession,
    RefreshTokenRecord ProposedRefreshToken);

internal enum AuthenticatedSessionBootstrapWriteStatus
{
    Created = 0,
    AlreadyApplied = 1,
    AccountUnavailable = 2,
    Conflict = 3,
    Unavailable = 4,
}

/// <summary>
/// Atomically verifies the exact account snapshot and inserts both session
/// records, or changes nothing.
/// </summary>
internal interface IAuthenticatedSessionBootstrapWriter
{
    ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
        AuthenticatedSessionBootstrapCommand command,
        CancellationToken cancellationToken);
}

internal sealed record AuthenticatedSessionBootstrapResult(
    AuthenticatedSessionBootstrapWriteStatus Status,
    Guid? SessionId,
    Guid? TokenFamilyId)
{
    public override string ToString() =>
        $"{nameof(AuthenticatedSessionBootstrapResult)} {{ Status = {Status}, " +
        $"SessionId = {(SessionId.HasValue ? "[REDACTED]" : "[MISSING]")}, " +
        $"TokenFamilyId = {(TokenFamilyId.HasValue ? "[REDACTED]" : "[MISSING]")} }}";
}

internal static class AuthenticatedSessionBootstrapPolicy
{
    internal static readonly TimeSpan MaximumSessionLifetime = TimeSpan.FromDays(30);

    internal static void Validate(AuthenticatedSessionBootstrapRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateVersion(request.Version);
        IdentityContractValidator.Validate(request.Account);
        ValidateUtc(request.AuthenticatedAt, nameof(request.AuthenticatedAt));
        if (request.Account.CreatedAt > request.AuthenticatedAt ||
            request.Account.UpdatedAt > request.AuthenticatedAt)
        {
            throw new ArgumentException(
                "The authenticated account snapshot cannot be newer than authentication.",
                nameof(request));
        }
    }

    internal static void Validate(
        AuthenticatedSessionBootstrapMaterial material,
        AuthenticatedSessionBootstrapRequest request)
    {
        ArgumentNullException.ThrowIfNull(material);
        Validate(request);
        ValidateVersion(material.Version);
        ValidateId(material.SessionId, nameof(material.SessionId));
        ValidateId(material.TokenFamilyId, nameof(material.TokenFamilyId));
        ValidateId(material.RefreshTokenRecordId, nameof(material.RefreshTokenRecordId));
        ValidateUtc(material.SessionExpiresAt, nameof(material.SessionExpiresAt));
        ValidateUtc(material.RefreshTokenExpiresAt, nameof(material.RefreshTokenExpiresAt));

        if (material.SessionId == material.TokenFamilyId ||
            material.SessionId == material.RefreshTokenRecordId ||
            material.TokenFamilyId == material.RefreshTokenRecordId)
        {
            throw new ArgumentException(
                "Session, family, and refresh-record IDs must be independent.",
                nameof(material));
        }

        if (material.SessionExpiresAt <= request.AuthenticatedAt ||
            material.SessionExpiresAt - request.AuthenticatedAt >
                MaximumSessionLifetime ||
            material.RefreshTokenExpiresAt <= request.AuthenticatedAt ||
            material.RefreshTokenExpiresAt > material.SessionExpiresAt)
        {
            throw new ArgumentException(
                "Session and refresh expiry must be positive, bounded, and nested.",
                nameof(material));
        }

        IdentityContractValidator.Validate(
            CreateRefreshToken(material, request.AuthenticatedAt));
    }

    internal static void Validate(AuthenticatedSessionBootstrapCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateVersion(command.Version);
        IdentityContractValidator.Validate(command.ExpectedAccount);
        IdentityContractValidator.Validate(command.ProposedSession);
        IdentityContractValidator.Validate(command.ProposedRefreshToken);

        if (command.ExpectedAccount.Status != UserAccountStatus.Active ||
            command.ProposedSession.UserAccountId != command.ExpectedAccount.Id ||
            command.ProposedRefreshToken.SessionId != command.ProposedSession.Id ||
            command.ProposedRefreshToken.TokenFamilyId !=
                command.ProposedSession.TokenFamilyId ||
            command.ProposedRefreshToken.CreatedAt !=
                command.ProposedSession.CreatedAt ||
            command.ProposedRefreshToken.ExpiresAt >
                command.ProposedSession.ExpiresAt ||
            command.ProposedSession.RevokedAt is not null ||
            command.ProposedRefreshToken.RotatedToTokenId is not null ||
            command.ProposedRefreshToken.RevokedAt is not null ||
            command.ProposedRefreshToken.ReuseDetectedAt is not null)
        {
            throw new ArgumentException(
                "Bootstrap command must describe one fresh owned session family.",
                nameof(command));
        }
    }

    internal static AuthenticatedSessionBootstrapCommand CreateCommand(
        AuthenticatedSessionBootstrapRequest request,
        AuthenticatedSessionBootstrapMaterial material)
    {
        Validate(material, request);
        var session = new UserSession(
            IdentityContractValidator.CurrentVersion,
            material.SessionId,
            request.Account.Id,
            material.TokenFamilyId,
            request.AuthenticatedAt,
            material.SessionExpiresAt,
            null);
        var command = new AuthenticatedSessionBootstrapCommand(
            IdentityContractValidator.CurrentVersion,
            request.Account,
            session,
            CreateRefreshToken(material, request.AuthenticatedAt));
        Validate(command);
        return command;
    }

    private static RefreshTokenRecord CreateRefreshToken(
        AuthenticatedSessionBootstrapMaterial material,
        DateTimeOffset createdAt) =>
        new(
            IdentityContractValidator.CurrentVersion,
            material.RefreshTokenRecordId,
            material.SessionId,
            material.TokenFamilyId,
            material.RefreshTokenHash,
            createdAt,
            material.RefreshTokenExpiresAt,
            null,
            null,
            null);

    private static void ValidateVersion(int version) =>
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            version,
            IdentityContractValidator.CurrentVersion);

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Opaque ID cannot be empty.", parameterName);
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

/// <summary>
/// Unregistered provider-neutral coordinator for one atomic authenticated
/// session bootstrap.
/// </summary>
internal sealed class AuthenticatedSessionBootstrapCoordinator
{
    private readonly IAuthenticatedSessionBootstrapMaterialSource materialSource;
    private readonly IAuthenticatedSessionBootstrapWriter writer;

    internal AuthenticatedSessionBootstrapCoordinator(
        IAuthenticatedSessionBootstrapMaterialSource materialSource,
        IAuthenticatedSessionBootstrapWriter writer)
    {
        ArgumentNullException.ThrowIfNull(materialSource);
        ArgumentNullException.ThrowIfNull(writer);
        this.materialSource = materialSource;
        this.writer = writer;
    }

    internal async ValueTask<AuthenticatedSessionBootstrapResult> CreateAsync(
        AuthenticatedSessionBootstrapRequest request,
        CancellationToken cancellationToken)
    {
        AuthenticatedSessionBootstrapPolicy.Validate(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Account.Status != UserAccountStatus.Active)
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable);
        }

        AuthenticatedSessionBootstrapMaterial? material;
        try
        {
            material = await materialSource.CreateAsync(
                request.Account.Id,
                request.AuthenticatedAt,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        if (material is null)
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        AuthenticatedSessionBootstrapCommand command;
        try
        {
            command = AuthenticatedSessionBootstrapPolicy.CreateCommand(
                request,
                material);
        }
        catch (ArgumentException)
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        AuthenticatedSessionBootstrapWriteStatus status;
        try
        {
            status = await writer.CreateAsync(
                command,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        if (!Enum.IsDefined(status))
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        return status is AuthenticatedSessionBootstrapWriteStatus.Created or
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied
            ? new(status, command.ProposedSession.Id, command.ProposedSession.TokenFamilyId)
            : Result(status);
    }

    private static AuthenticatedSessionBootstrapResult Result(
        AuthenticatedSessionBootstrapWriteStatus status) =>
        new(status, null, null);
}
