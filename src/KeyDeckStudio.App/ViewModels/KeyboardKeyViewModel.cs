using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.Core.KeyboardLayouts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class KeyboardKeyViewModel : ObservableObject
{
    private const double Unit = 68;
    private const double Gap = 6;
    private bool isPressed;
    private bool isSelected;
    private bool isAssigned;
    private bool isBindingDisabled;
    private string? actionSummary;
    private string? assignmentBadge;

    public KeyboardKeyViewModel(KeyboardKeyDefinition definition)
    {
        Definition = definition;
        Left = (definition.Column + definition.XOffset) * Unit;
        Top = (definition.Row + definition.YOffset) * Unit;
        Width = Math.Max(28, definition.Width * Unit - Gap);
        Height = Math.Max(28, definition.Height * Unit - Gap);
    }

    public KeyboardKeyDefinition Definition { get; }

    public string Label => Definition.Label;

    public string? SecondaryLabel => Definition.SecondaryLabel;

    public string KeyId => Definition.Id;

    public double Left { get; }

    public double Top { get; }

    public double Width { get; }

    public double Height { get; }

    public bool IsPressed { get => isPressed; set => SetProperty(ref isPressed, value); }

    public bool IsSelected { get => isSelected; set => SetProperty(ref isSelected, value); }

    public bool IsAssigned { get => isAssigned; set => SetProperty(ref isAssigned, value); }

    public bool IsBindingDisabled
    {
        get => isBindingDisabled;
        private set => SetProperty(ref isBindingDisabled, value);
    }

    public string? ActionSummary
    {
        get => actionSummary;
        private set
        {
            if (SetProperty(ref actionSummary, value))
            {
                OnPropertyChanged(nameof(HasActionSummary));
            }
        }
    }

    public bool HasActionSummary => !string.IsNullOrWhiteSpace(ActionSummary);

    public string? AssignmentBadge
    {
        get => assignmentBadge;
        private set
        {
            if (SetProperty(ref assignmentBadge, value))
            {
                OnPropertyChanged(nameof(HasAssignmentBadge));
            }
        }
    }

    public bool HasAssignmentBadge => !string.IsNullOrWhiteSpace(AssignmentBadge);

    public string PhysicalIdentity =>
        $"Scan 0x{Definition.ScanCode:X2} · {(Definition.IsExtended ? "Extended" : "Standard")}";

    public void SetAssignmentVisual(string? summary, string? badge, bool isDisabled)
    {
        ActionSummary = summary;
        AssignmentBadge = badge;
        IsBindingDisabled = isDisabled;
    }
}
