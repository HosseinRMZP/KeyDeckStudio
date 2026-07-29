using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal enum CommunityGoogleAuditCategory
{
    ReadinessAdmission = 0,
    RuntimeStartup = 1,
    RuntimeShutdown = 2,
    AuthorizationPreparation = 3,
    CallbackCompletion = 4,
}

internal enum CommunityGoogleAuditOutcome
{
    Accepted = 0,
    Rejected = 1,
    Failed = 2,
    TimedOut = 3,
    Cancelled = 4,
}

internal sealed record CommunityGoogleAuditEvent(
    int Version,
    CommunityGoogleAuditCategory Category,
    CommunityGoogleAuditOutcome Outcome,
    DateTimeOffset OccurredAtUtc)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuditEvent)} {{ Version = {Version}, " +
        $"Category = {Category}, Outcome = {Outcome}, " +
        $"OccurredAtUtc = [REDACTED] }}";
}

internal interface ICommunityGoogleAuditSink
{
    ValueTask WriteAsync(
        CommunityGoogleAuditEvent auditEvent,
        CancellationToken cancellationToken);
}

internal sealed class CommunityGoogleAuditDeliveryResult
{
    private CommunityGoogleAuditDeliveryResult(bool isDelivered)
    {
        IsDelivered = isDelivered;
    }

    internal static CommunityGoogleAuditDeliveryResult Delivered { get; } =
        new(true);

    internal static CommunityGoogleAuditDeliveryResult Unavailable { get; } =
        new(false);

    internal bool IsDelivered { get; }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuditDeliveryResult)} {{ " +
        $"IsDelivered = {IsDelivered}, Sink = [REDACTED] }}";
}

/// <summary>
/// Validates and writes one value-free audit event under one hard bound.
/// </summary>
internal sealed class CommunityGoogleMinimalAuditWriter
{
    internal static readonly TimeSpan MaximumWriteTimeout =
        TimeSpan.FromMilliseconds(500);
    internal static readonly TimeSpan MaximumEventAge =
        TimeSpan.FromMinutes(5);

    private readonly ICommunityGoogleAuditSink sink;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan writeTimeout;

    internal CommunityGoogleMinimalAuditWriter(
        ICommunityGoogleAuditSink sink,
        TimeProvider timeProvider,
        TimeSpan writeTimeout)
    {
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (writeTimeout <= TimeSpan.Zero ||
            writeTimeout > MaximumWriteTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(writeTimeout));
        }

        this.sink = sink;
        this.timeProvider = timeProvider;
        this.writeTimeout = writeTimeout;
    }

    internal async ValueTask<CommunityGoogleAuditDeliveryResult> WriteAsync(
        CommunityGoogleAuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        cancellationToken.ThrowIfCancellationRequested();
        var nowUtc = timeProvider.GetUtcNow().ToUniversalTime();
        if (!IsValid(auditEvent, nowUtc))
        {
            return CommunityGoogleAuditDeliveryResult.Unavailable;
        }

        using var timeoutCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCancellation.CancelAfter(writeTimeout);
        try
        {
            await sink.WriteAsync(auditEvent, timeoutCancellation.Token)
                .AsTask()
                .WaitAsync(writeTimeout, cancellationToken)
                .ConfigureAwait(false);
            return CommunityGoogleAuditDeliveryResult.Delivered;
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return CommunityGoogleAuditDeliveryResult.Unavailable;
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleMinimalAuditWriter)} {{ " +
        $"Timeout = [BOUNDED], Sink = [REDACTED] }}";

    private static bool IsValid(
        CommunityGoogleAuditEvent auditEvent,
        DateTimeOffset nowUtc) =>
        auditEvent.Version == IdentityContractValidator.CurrentVersion &&
        Enum.IsDefined(auditEvent.Category) &&
        Enum.IsDefined(auditEvent.Outcome) &&
        auditEvent.OccurredAtUtc.Offset == TimeSpan.Zero &&
        auditEvent.OccurredAtUtc <= nowUtc &&
        nowUtc - auditEvent.OccurredAtUtc <= MaximumEventAge;
}
