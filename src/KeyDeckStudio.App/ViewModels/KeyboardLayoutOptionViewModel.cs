using KeyDeckStudio.Core.KeyboardLayouts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed record KeyboardLayoutOptionViewModel(KeyboardLayoutDefinition Definition)
{
    public string Id => Definition.Id;

    public string DisplayName => $"{Definition.Name} · {Definition.Keys.Count} keys";
}
