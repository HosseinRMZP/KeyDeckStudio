namespace KeyDeckStudio.App;

public partial class MainWindow : System.Windows.Window
{
    internal const string KeyboardDesignerSmokeArgument = "--smoke-open-keyboard-designer";
    internal const string AccessibilityLayoutSmokeArgument = "--smoke-verify-accessibility-layout";

    public MainWindow()
    {
        InitializeComponent();
    }

    internal async Task OpenKeyboardDesignerForSmokeTestAsync()
    {
        KeyboardDesignerTab.IsSelected = true;
        await Dispatcher.InvokeAsync(
            UpdateLayout,
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    internal async Task VerifyAccessibilityLayoutForSmokeTestAsync()
    {
        KeyboardDesignerTab.IsSelected = true;
        Width = MinWidth;
        Height = MinHeight;
        await Dispatcher.InvokeAsync(
            UpdateLayout,
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        if (KeyboardDesignerTab.Content is not System.Windows.FrameworkElement designerView)
        {
            throw new InvalidOperationException("Keyboard Designer content was not created.");
        }

        UiSmokeVerifier.VerifyMinimumLayoutAndFocus(this, designerView);
        var originalDirection = FlowDirection;
        FlowDirection = System.Windows.FlowDirection.RightToLeft;
        await Dispatcher.InvokeAsync(
            UpdateLayout,
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        UiSmokeVerifier.VerifyPhysicalCanvasDirection(designerView);
        FlowDirection = originalDirection;
    }
}
