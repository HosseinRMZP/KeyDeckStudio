namespace KeyDeckStudio.Contracts;

/// <summary>
/// Represents one versioned, bounded request sent from the desktop UI to the Agent.
/// </summary>
/// <param name="ProtocolVersion">IPC schema version.</param>
/// <param name="RequestId">Caller-generated correlation identifier.</param>
/// <param name="Kind">Requested operation.</param>
/// <param name="Mode">Mode payload for <see cref="AgentRequestKind.SetMode"/>.</param>
/// <param name="DeviceId">Device payload for <see cref="AgentRequestKind.SelectDevice"/>.</param>
/// <param name="Binding">Binding payload for <see cref="AgentRequestKind.SaveNotepadBinding"/>.</param>
/// <param name="BindingId">Binding identifier for <see cref="AgentRequestKind.DeleteBinding"/>.</param>
/// <param name="Nickname">Nickname payload for <see cref="AgentRequestKind.RenameDevice"/>.</param>
/// <param name="LayoutId">Layout payload for <see cref="AgentRequestKind.SetDeviceLayout"/>.</param>
public sealed record AgentRequest(
    int ProtocolVersion,
    Guid RequestId,
    AgentRequestKind Kind,
    GlobalOperatingModeDto? Mode = null,
    string? DeviceId = null,
    BindingDto? Binding = null,
    Guid? BindingId = null,
    string? Nickname = null,
    string? LayoutId = null);
