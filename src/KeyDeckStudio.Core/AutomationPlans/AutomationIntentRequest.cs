using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.AutomationPlans;

/// <summary>A transient user request plus explicitly selected local context.</summary>
public sealed class AutomationIntentRequest
{
    /// <summary>Largest accepted natural-language request.</summary>
    public const int MaximumTextLength = 2_000;

    /// <summary>Largest accepted count of opaque preselected local media references.</summary>
    public const int MaximumMediaReferenceCount = 8;

    /// <summary>Initializes an intent without reading files or performing side effects.</summary>
    public AutomationIntentRequest(
        string userText,
        AutomationKeySelection? selectedKey = null,
        IEnumerable<string>? selectedMediaReferenceIds = null)
    {
        ArgumentNullException.ThrowIfNull(userText);
        UserText = userText;
        SelectedKey = selectedKey;

        var mediaReferences = selectedMediaReferenceIds?.ToArray() ?? [];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            mediaReferences.Length,
            MaximumMediaReferenceCount);
        if (mediaReferences.Any(reference =>
                string.IsNullOrWhiteSpace(reference) || reference.Length > 128 || reference.Any(char.IsControl)))
        {
            throw new ArgumentException(
                "Media references must be bounded opaque identifiers.",
                nameof(selectedMediaReferenceIds));
        }

        SelectedMediaReferenceIds = new ReadOnlyCollection<string>(mediaReferences);
    }

    /// <summary>Gets the transient original request. It must not be logged as diagnostics.</summary>
    public string UserText { get; }

    /// <summary>Gets the explicitly selected physical key, when available.</summary>
    public AutomationKeySelection? SelectedKey { get; }

    /// <summary>Gets opaque references selected by the user, never file paths authored by a provider.</summary>
    public IReadOnlyList<string> SelectedMediaReferenceIds { get; }
}

/// <summary>Explicit physical-key context supplied by the existing keyboard designer.</summary>
public sealed record AutomationKeySelection(
    string DeviceId,
    ushort ScanCode,
    ushort VirtualKey,
    bool IsExtended);
