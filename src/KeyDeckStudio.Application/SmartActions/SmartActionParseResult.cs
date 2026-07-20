namespace KeyDeckStudio.Application.SmartActions;

/// <summary>Result of converting one transient prompt into an inert proposal.</summary>
/// <param name="Status">Typed parse outcome.</param>
/// <param name="Proposal">Proposal only when <paramref name="Status"/> is successful.</param>
public sealed record SmartActionParseResult(
    SmartActionParseStatus Status,
    SmartActionProposal? Proposal = null)
{
    /// <summary>Gets whether a supported proposal was produced.</summary>
    public bool IsSuccess => Status == SmartActionParseStatus.Success && Proposal is not null;
}
