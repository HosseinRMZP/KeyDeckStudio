namespace KeyDeckStudio.Application.SmartActions;

/// <summary>A typed, inert action proposal that cannot execute itself.</summary>
/// <param name="Kind">Supported action category.</param>
/// <param name="TextValue">Explicit text for a text proposal, otherwise <see langword="null"/>.</param>
/// <param name="WebsiteUrl">Normalized explicit HTTPS address for a website proposal.</param>
/// <param name="DelayMilliseconds">Reviewed delay for the fixed Notepad-text sequence.</param>
public sealed record SmartActionProposal(
    SmartActionProposalKind Kind,
    string? TextValue = null,
    string? WebsiteUrl = null,
    int? DelayMilliseconds = null);
