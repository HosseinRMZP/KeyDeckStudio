using System.IO;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class SequenceStepViewModel(int position, SequenceActionDto action)
{
    public SequenceActionDto Action { get; } = action;

    public string DisplayText { get; } = $"{position}. {FormatAction(action)}";

    private static string FormatAction(SequenceActionDto action) => action.ActionKind switch
    {
        BindingActionKindDto.Notepad => "Open Notepad",
        BindingActionKindDto.Application => $"Open {Path.GetFileNameWithoutExtension(action.ExecutablePath)}",
        BindingActionKindDto.Audio => $"Play {Path.GetFileName(action.AudioFilePath)}",
        BindingActionKindDto.Text => $"Type: {CreatePreview(action.TextValue)}",
        BindingActionKindDto.Delay => $"Wait {action.DelayMilliseconds} ms",
        _ => "Unsupported action",
    };

    private static string CreatePreview(string? value)
    {
        const int maximumPreviewLength = 42;
        if (string.IsNullOrEmpty(value) || value.Length <= maximumPreviewLength)
        {
            return value ?? string.Empty;
        }

        return value[..maximumPreviewLength] + "…";
    }
}
