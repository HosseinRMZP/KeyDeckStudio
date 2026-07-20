using System.Text.Json;
using System.Text.Json.Serialization;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.KeyboardLayouts;

namespace KeyDeckStudio.Infrastructure.KeyboardLayouts;

/// <summary>Loads strict, versioned keyboard-layout JSON embedded in the product.</summary>
public sealed class JsonKeyboardLayoutRepository : IKeyboardLayoutRepository
{
    private const string ResourcePrefix = "KeyDeckStudio.Infrastructure.KeyboardLayouts.BuiltIn.";
    private static readonly string[] ResourceNames =
        [
            "standalone-numpad.json",
            "full-size-ansi-104.json",
            "tkl-ansi-87.json",
            "generic-ansi-101.json",
        ];
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = false,
        MaxDepth = 16,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <inheritdoc />
    public async Task<IReadOnlyList<KeyboardLayoutDefinition>> GetBuiltInAsync(
        CancellationToken cancellationToken)
    {
        var layouts = new List<KeyboardLayoutDefinition>(ResourceNames.Length);
        foreach (var resourceName in ResourceNames)
        {
            layouts.Add(await LoadResourceAsync(resourceName, cancellationToken).ConfigureAwait(false));
        }

        return layouts;
    }

    /// <inheritdoc />
    public async Task<KeyboardLayoutDefinition?> GetByIdAsync(
        string layoutId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutId);
        var layouts = await GetBuiltInAsync(cancellationToken).ConfigureAwait(false);
        return layouts.FirstOrDefault(layout =>
            string.Equals(layout.Id, layoutId, StringComparison.Ordinal));
    }

    /// <summary>Strictly deserializes and validates one layout stream.</summary>
    public static async Task<KeyboardLayoutDefinition> LoadAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var layout = await JsonSerializer.DeserializeAsync<KeyboardLayoutDefinition>(
                stream,
                SerializerOptions,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidDataException("Keyboard-layout JSON cannot be null.");
        KeyboardLayoutValidator.Validate(layout);
        return layout;
    }

    private static async Task<KeyboardLayoutDefinition> LoadResourceAsync(
        string resourceName,
        CancellationToken cancellationToken)
    {
        await using var stream = typeof(JsonKeyboardLayoutRepository).Assembly.GetManifestResourceStream(
            ResourcePrefix + resourceName)
            ?? throw new InvalidOperationException($"Embedded keyboard layout '{resourceName}' was not found.");
        return await LoadAsync(stream, cancellationToken).ConfigureAwait(false);
    }
}
