namespace KeyDeckStudio.App;

public partial class MainWindow : System.Windows.Window
{
    internal const string KeyboardDesignerSmokeArgument = "--smoke-open-keyboard-designer";
    internal const string AccessibilityLayoutSmokeArgument = "--smoke-verify-accessibility-layout";

    internal MainWindow(ViewModels.MediaLibraryViewModel mediaLibrary)
    {
        InitializeComponent();
        MediaLibrary.DataContext = mediaLibrary;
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
        if (!QuickSetupTab.IsSelected || !ReferenceEquals(WorkspaceTabs.SelectedItem, QuickSetupTab))
        {
            throw new InvalidOperationException("Quick Setup is not the default startup tab.");
        }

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
        await VerifyResponsiveDesignerSizeAsync(designerView, width: 1366, height: 768);
        await UiSmokeVerifier.VerifyKeyboardNavigationAsync(designerView);
        await UiSmokeVerifier.VerifyScreenReaderSemanticsAsync(this, designerView);
        await UiSmokeVerifier.VerifyLocalizationParityAsync(this, designerView);
        await UiSmokeVerifier.VerifyDeviceSelectionFeedbackAsync(designerView);
        await VerifyResponsiveDesignerSizeAsync(designerView, width: 1920, height: 1080);
        var originalDirection = FlowDirection;
        FlowDirection = System.Windows.FlowDirection.RightToLeft;
        await VerifyResponsiveDesignerSizeAsync(designerView, width: 1366, height: 768);
        await VerifyResponsiveDesignerSizeAsync(designerView, width: 1920, height: 1080);
        UiSmokeVerifier.VerifyPhysicalCanvasDirection(designerView);
        FlowDirection = originalDirection;
    }

    private async Task VerifyResponsiveDesignerSizeAsync(
        System.Windows.FrameworkElement designerView,
        double width,
        double height)
    {
        Width = width;
        Height = height;
        await Dispatcher.InvokeAsync(
            UpdateLayout,
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        UiSmokeVerifier.VerifyResponsiveDesignerLayout(this, designerView, width, height);
    }
}
