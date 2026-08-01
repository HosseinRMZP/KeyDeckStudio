using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Application.SmartActions;

/// <summary>
/// Converts bounded Persian or English prompts into inert, typed proposals without
/// network access, generated code, shell commands, or side effects.
/// </summary>
public sealed class DeterministicSmartActionParser
{
    /// <summary>Maximum transient prompt length accepted by the local planner.</summary>
    public const int MaximumPromptLength = 2_000;

    /// <summary>Reviewed focus-settling delay in the fixed Notepad-text sequence.</summary>
    public const int NotepadTextDelayMilliseconds = 750;

    private static readonly string[] TextTerms =
        ["بنویس", "تایپ", "متن", "write", "type", "insert text"];

    private static readonly string[] AudioTerms =
        ["ویس", "صدا", "آهنگ", "موسیقی", "audio", "voice", "sound", "music"];

    private static readonly string[] NotepadTerms =
        ["نوت پد", "نوت‌پد", "دفترچه یادداشت", "notepad"];

    private static readonly string[] ApplicationTerms =
        ["باز کن", "اجرا کن", "برنامه", "نرم افزار", "نرم‌افزار", "open", "launch", "run app", "application"];

    private static readonly string[] TextMarkers =
        ["تایپ کن", "بنویس", "insert text", "type", "write", "متن"];

    /// <summary>Parses one prompt without retaining it or performing any action.</summary>
    /// <param name="prompt">Transient user-authored request.</param>
    /// <returns>A typed result suitable for review in the UI.</returns>
    public static SmartActionParseResult Parse(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return new SmartActionParseResult(SmartActionParseStatus.MoreDetailRequired);
        }

        if (prompt.Length > MaximumPromptLength)
        {
            return new SmartActionParseResult(SmartActionParseStatus.PromptTooLong);
        }

        var normalized = NormalizeForMatching(prompt);
        if (TryExtractUrlToken(prompt, out var urlToken, out var hasUrlToken))
        {
            if (!ApprovedWebsitePolicy.TryNormalize(urlToken, out var normalizedUrl))
            {
                return new SmartActionParseResult(SmartActionParseStatus.InvalidWebsiteUrl);
            }

            return Success(new SmartActionProposal(
                SmartActionProposalKind.Website,
                WebsiteUrl: normalizedUrl));
        }

        if (hasUrlToken)
        {
            return new SmartActionParseResult(SmartActionParseStatus.InvalidWebsiteUrl);
        }

        var notepadIndex = FindFirst(normalized, NotepadTerms);
        var textIndex = FindFirst(normalized, TextMarkers);
        if (notepadIndex >= 0 && textIndex >= 0)
        {
            if (notepadIndex >= textIndex || !HasSequenceConnector(normalized, notepadIndex, textIndex))
            {
                return new SmartActionParseResult(SmartActionParseStatus.AmbiguousSequenceOrder);
            }

            if (!TryExtractExplicitText(prompt, out var sequenceText))
            {
                return new SmartActionParseResult(SmartActionParseStatus.TextValueRequired);
            }

            try
            {
                var action = new InsertTextAction(sequenceText);
                return Success(new SmartActionProposal(
                    SmartActionProposalKind.NotepadTextSequence,
                    TextValue: action.Text,
                    DelayMilliseconds: NotepadTextDelayMilliseconds));
            }
            catch (ArgumentException)
            {
                return new SmartActionParseResult(SmartActionParseStatus.InvalidTextValue);
            }
        }

        if (ContainsAny(normalized, TextTerms))
        {
            if (!TryExtractExplicitText(prompt, out var textValue))
            {
                return new SmartActionParseResult(SmartActionParseStatus.TextValueRequired);
            }

            try
            {
                var action = new InsertTextAction(textValue);
                return Success(new SmartActionProposal(SmartActionProposalKind.Text, action.Text));
            }
            catch (ArgumentException)
            {
                return new SmartActionParseResult(SmartActionParseStatus.InvalidTextValue);
            }
        }

        if (ContainsAny(normalized, AudioTerms))
        {
            return Success(new SmartActionProposal(SmartActionProposalKind.Audio));
        }

        if (ContainsAny(normalized, NotepadTerms))
        {
            return Success(new SmartActionProposal(SmartActionProposalKind.Notepad));
        }

        if (ContainsAny(normalized, ApplicationTerms))
        {
            return Success(new SmartActionProposal(SmartActionProposalKind.Application));
        }

        return new SmartActionParseResult(SmartActionParseStatus.MoreDetailRequired);
    }

    private static SmartActionParseResult Success(SmartActionProposal proposal) =>
        new(SmartActionParseStatus.Success, proposal);

    private static bool TryExtractExplicitText(string prompt, out string textValue)
    {
        foreach (var quotePair in new[] { ('«', '»'), ('“', '”'), ('"', '"') })
        {
            var start = prompt.IndexOf(quotePair.Item1);
            var end = start >= 0 ? prompt.IndexOf(quotePair.Item2, start + 1) : -1;
            if (start >= 0 && end > start + 1)
            {
                textValue = prompt[(start + 1)..end].Trim();
                return textValue.Length > 0;
            }
        }

        var selectedMarker = TextMarkers
            .Select(marker => (Marker: marker, Index: prompt.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase)))
            .Where(match => match.Index >= 0)
            .OrderByDescending(match => match.Index)
            .FirstOrDefault();
        if (selectedMarker.Index >= 0 && selectedMarker.Marker is not null)
        {
            var candidate = prompt[(selectedMarker.Index + selectedMarker.Marker.Length)..]
                .TrimStart(' ', '\t', ':', '：', '-', '—', '،');
            if (candidate.StartsWith("که ", StringComparison.Ordinal))
            {
                candidate = candidate[3..].TrimStart();
            }

            if (candidate.Length > 0)
            {
                textValue = candidate;
                return true;
            }
        }

        textValue = string.Empty;
        return false;
    }

    private static string NormalizeForMatching(string value) => value
        .Trim()
        .ToLowerInvariant()
        .Replace('ي', 'ی')
        .Replace('ك', 'ک');

    private static bool ContainsAny(string value, IEnumerable<string> terms) =>
        terms.Any(term => value.Contains(term, StringComparison.Ordinal));

    private static int FindFirst(string value, IEnumerable<string> terms) => terms
        .Select(term => value.IndexOf(term, StringComparison.Ordinal))
        .Where(index => index >= 0)
        .DefaultIfEmpty(-1)
        .Min();

    private static bool HasSequenceConnector(string value, int firstIndex, int secondIndex)
    {
        var between = value[firstIndex..secondIndex];
        return ContainsAny(between, ["بعد", "سپس", " و ", "then", "and"]);
    }

    private static bool TryExtractUrlToken(string prompt, out string urlToken, out bool hasUrlToken)
    {
        var matches = new List<string>(capacity: 2);
        foreach (var token in prompt.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = token.Trim('"', '\'', '«', '»', '“', '”', '(', ')', '[', ']', '{', '}', '،', ',', '؛', ';', '!', '؟', '.');
            if (candidate.Contains("://", StringComparison.Ordinal))
            {
                matches.Add(candidate);
            }
        }

        hasUrlToken = matches.Count > 0;
        urlToken = matches.Count == 1 ? matches[0] : string.Empty;
        return matches.Count == 1;
    }
}
