namespace KeyDeckStudio.Application.SmartActions;

/// <summary>Bounded outcomes from parsing one local natural-language request.</summary>
public enum SmartActionParseStatus
{
    /// <summary>A supported proposal was produced.</summary>
    Success = 0,

    /// <summary>The request did not identify a supported action.</summary>
    MoreDetailRequired = 1,

    /// <summary>A text intent was found but no explicit text value was supplied.</summary>
    TextValueRequired = 2,

    /// <summary>The explicit text violates the text-action boundary.</summary>
    InvalidTextValue = 3,

    /// <summary>The prompt exceeds the local planner boundary.</summary>
    PromptTooLong = 4,

    /// <summary>An explicit web address was present but violated the reviewed HTTPS boundary.</summary>
    InvalidWebsiteUrl = 5,

    /// <summary>Notepad and text were requested without a supported explicit ordering.</summary>
    AmbiguousSequenceOrder = 6,
}
