namespace KeyDeckStudio.Community.Api;

/// <summary>Closed outcomes for a server-owned browser callback reference.</summary>
internal enum CommunityGoogleCallbackCorrelationStatus
{
    Resolved = 0,
    NotFound = 1,
    Expired = 2,
}

/// <summary>Reference-free result exposing an attempt ID only after resolution.</summary>
internal sealed record CommunityGoogleCallbackCorrelationResult(
    CommunityGoogleCallbackCorrelationStatus Status,
    Guid? AuthorizationAttemptId)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleCallbackCorrelationResult)} {{ Status = {Status}, " +
        $"AuthorizationAttemptId = " +
        $"{(AuthorizationAttemptId is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Resolves one borrowed short-lived browser reference outside callback query data.
/// </summary>
internal interface ICommunityGoogleCallbackCorrelationResolver
{
    ValueTask<CommunityGoogleCallbackCorrelationResult> ResolveAsync(
        ProtectedConfigurationSecret reference,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);
}
