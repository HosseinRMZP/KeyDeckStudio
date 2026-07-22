using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class SequenceStepViewModel(int position, SequenceActionDto action, string description)
{
    public SequenceActionDto Action { get; } = action;

    public string DisplayText { get; } = $"{position}. {description}";
}
