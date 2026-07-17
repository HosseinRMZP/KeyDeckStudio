namespace KeyDeckStudio.Contracts;

/// <summary>
/// Represents one versioned, correlated Agent response.
/// </summary>
/// <param name="ProtocolVersion">IPC schema version.</param>
/// <param name="RequestId">Identifier copied from the request.</param>
/// <param name="IsSuccess">Whether the request completed successfully.</param>
/// <param name="ErrorCode">Stable failure code, when unsuccessful.</param>
/// <param name="ErrorMessage">Safe failure summary, when unsuccessful.</param>
/// <param name="Snapshot">Updated Agent snapshot when supplied by the operation.</param>
public sealed record AgentResponse(
    int ProtocolVersion,
    Guid RequestId,
    bool IsSuccess,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    AgentSnapshotDto? Snapshot = null)
{
    /// <summary>Creates a successful response using the current protocol version.</summary>
    /// <param name="requestId">Request correlation identifier.</param>
    /// <param name="snapshot">Optional updated snapshot.</param>
    /// <returns>A successful response.</returns>
    public static AgentResponse CreateSuccess(Guid requestId, AgentSnapshotDto? snapshot = null) =>
        new(PipeProtocolConstants.CurrentVersion, requestId, true, Snapshot: snapshot);

    /// <summary>Creates a failed response using the current protocol version.</summary>
    /// <param name="requestId">Request correlation identifier.</param>
    /// <param name="errorCode">Stable failure code.</param>
    /// <param name="errorMessage">Safe failure summary.</param>
    /// <returns>A failed response.</returns>
    public static AgentResponse CreateFailure(Guid requestId, string errorCode, string errorMessage) =>
        new(PipeProtocolConstants.CurrentVersion, requestId, false, errorCode, errorMessage);
}
