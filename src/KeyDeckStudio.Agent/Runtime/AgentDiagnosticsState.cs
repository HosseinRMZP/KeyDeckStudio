namespace KeyDeckStudio.Agent.Runtime;

internal sealed class AgentDiagnosticsState
{
    private const int MaximumErrorLength = 2_048;
    private string? recentError;

    public string? RecentError => Volatile.Read(ref recentError);

    public void RecordError(string safeMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(safeMessage);
        var bounded = safeMessage.Length <= MaximumErrorLength
            ? safeMessage
            : safeMessage[..MaximumErrorLength];
        Volatile.Write(ref recentError, bounded);
    }
}
