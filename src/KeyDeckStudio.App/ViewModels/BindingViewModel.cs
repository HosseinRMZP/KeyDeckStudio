using System.IO;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class BindingViewModel(BindingDto binding)
{
    public Guid Id { get; } = binding.Id;

    public string Name { get; } = binding.ActionKind switch
    {
        BindingActionKindDto.Notepad => "Key binding → Notepad",
        BindingActionKindDto.Application => $"Key binding → {Path.GetFileNameWithoutExtension(binding.ExecutablePath)}",
        BindingActionKindDto.Audio => $"Key binding → Play {Path.GetFileName(binding.AudioFilePath)}",
        BindingActionKindDto.Text => "Key binding → Insert approved text",
        BindingActionKindDto.Website => $"Key binding → Open {GetWebsiteHost(binding.WebsiteUrl)}",
        BindingActionKindDto.Sequence => $"Key binding → Sequence ({binding.SequenceActions?.Count ?? 0} actions)",
        _ => "Key binding → Unsupported",
    };

    private static string GetWebsiteHost(string? websiteUrl) =>
        Uri.TryCreate(websiteUrl, UriKind.Absolute, out var uri) ? uri.Host : "approved website";

    public string Detail { get; } =
        $"Scan 0x{binding.Trigger.ScanCode:X2} · VK 0x{binding.Trigger.VirtualKey:X2} · " +
        $"Extended {binding.Trigger.IsExtended} · repeat off";
}
