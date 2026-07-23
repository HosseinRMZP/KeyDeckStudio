using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class AutomationProfileViewModel(AutomationProfileDto model)
{
    public Guid Id => model.Id;
    public string Name => model.Name;
    public long Revision => model.Revision;
    public Guid ActiveLayerId => model.ActiveLayerId;
    public IReadOnlyList<AutomationLayerViewModel> Layers { get; } =
        model.Layers.Select(layer => new AutomationLayerViewModel(layer, model.DefaultLayerId, model.ActiveLayerId)).ToArray();
}

internal sealed class AutomationLayerViewModel(
    AutomationLayerDto model,
    Guid defaultLayerId,
    Guid activeLayerId)
{
    public Guid Id => model.Id;
    public string Name => model.Name;
    public bool IsEnabled => model.IsEnabled;
    public bool IsDefault => model.Id == defaultLayerId;
    public bool IsActive => model.Id == activeLayerId;
    public int BindingCount => model.BindingCount;
    public string DisplayText => $"{Name} · {BindingCount} binding(s)";
}
