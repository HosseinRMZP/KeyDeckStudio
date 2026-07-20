using System.Windows.Controls;
using KeyDeckStudio.App.ViewModels;

namespace KeyDeckStudio.App.Views;

public partial class KeyboardDesignerView : UserControl
{
    public KeyboardDesignerView()
    {
        InitializeComponent();
    }

    private void FitKeyboard_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (DataContext is not MainViewModel viewModel ||
            viewModel.KeyboardCanvasWidth <= 0 ||
            viewModel.KeyboardCanvasHeight <= 0)
        {
            return;
        }

        var availableWidth = Math.Max(1, KeyboardScroller.ViewportWidth - 8);
        var availableHeight = Math.Max(1, KeyboardScroller.ViewportHeight - 8);
        viewModel.KeyboardZoom = Math.Min(
            availableWidth / viewModel.KeyboardCanvasWidth,
            availableHeight / viewModel.KeyboardCanvasHeight);
    }
}
