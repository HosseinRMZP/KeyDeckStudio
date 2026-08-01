using System.IO;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class BindingViewModel(BindingDto binding)
{
    public Guid Id { get; } = binding.Id;

    public string Name { get; } = GetName(binding);

    public string Detail { get; } = GetDetail(binding);

    public bool Matches(BindingDto candidate) =>
        Id == candidate.Id &&
        string.Equals(Name, GetName(candidate), StringComparison.Ordinal) &&
        string.Equals(Detail, GetDetail(candidate), StringComparison.Ordinal);

    private static string GetName(BindingDto binding) => binding.ActionKind switch
    {
        BindingActionKindDto.Notepad => "Key binding → Notepad",
        BindingActionKindDto.Application => $"Key binding → {Path.GetFileNameWithoutExtension(binding.ExecutablePath)}",
        BindingActionKindDto.Audio => $"Key binding → Play {Path.GetFileName(binding.AudioFilePath)}",
        BindingActionKindDto.Text => "Key binding → Insert approved text",
        BindingActionKindDto.NotepadText => "Key binding → Write approved text in Notepad",
        BindingActionKindDto.Website => $"Key binding → Open {GetWebsiteHost(binding.WebsiteUrl)}",
        BindingActionKindDto.Sequence => $"Key binding → Sequence ({binding.SequenceActions?.Count ?? 0} actions)",
        BindingActionKindDto.ControlledMedia =>
            $"Key binding → Controlled media ({binding.MediaReferenceId})",
        _ => "Key binding → Unsupported",
    };

    private static string GetWebsiteHost(string? websiteUrl) =>
        Uri.TryCreate(websiteUrl, UriKind.Absolute, out var uri) ? uri.Host : "approved website";

    private static string GetDetail(BindingDto binding) =>
        $"Scan 0x{binding.Trigger.ScanCode:X2} · VK 0x{binding.Trigger.VirtualKey:X2} · " +
        $"Extended {binding.Trigger.IsExtended} · repeat off";
}
