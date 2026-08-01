using System.Threading;
using System.Windows;
using System.Windows.Controls;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.App.Views;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AutomationComposerApprovalViewBindingTests
{
    [Fact]
    public Task ProductionCollapsesApprovalWhileEnabledHostBindsCommandAndResourcesMatch() =>
        RunOnStaThreadAsync(() =>
        {
            var application = new KeyDeckStudio.App.App();
            application.InitializeComponent();
            try
            {
                using var production = CreateViewModel(previewEnabled: false, workflowEnabled: false);
                var productionView = CreateMeasuredView(production);
                Assert.Same(
                    production.Devices,
                    Require<ComboBox>(productionView, "QuickSetupDeviceSelector").ItemsSource);
                Assert.Same(
                    production.RefreshCommand,
                    Require<Button>(productionView, "QuickSetupRefreshDevicesButton").Command);
                Assert.Same(
                    production.StartCaptureCommand,
                    Require<Button>(productionView, "QuickSetupCaptureButton").Command);
                Assert.Equal(
                    production.QuickSetupReadinessText,
                    Require<TextBlock>(productionView, "QuickSetupReadinessText").Text);
                Assert.Equal(
                    Visibility.Collapsed,
                    Require<FrameworkElement>(
                        productionView,
                        "AutomationComposerPreviewPanel").Visibility);

                using var enabled = CreateViewModel(previewEnabled: true, workflowEnabled: true);
                var enabledView = CreateMeasuredView(enabled);
                Assert.Equal(
                    Visibility.Visible,
                    Require<FrameworkElement>(
                        enabledView,
                        "AutomationComposerPreviewPanel").Visibility);
                Assert.Equal(
                    Visibility.Visible,
                    Require<FrameworkElement>(
                        enabledView,
                        "AutomationComposerApprovalPanel").Visibility);
                Assert.Same(
                    enabled.LocalAutomationWorkflowApproval.ConfirmAndSubmitCommand,
                    Require<Button>(
                        enabledView,
                        "AutomationComposerConfirmButton").Command);

                var english = LoadDictionary("Resources/Strings.en-US.xaml");
                var persian = LoadDictionary("Resources/Strings.fa-IR.xaml");
                var englishKeys = Keys(english);
                var persianKeys = Keys(persian);

                Assert.True(
                    englishKeys.SetEquals(persianKeys),
                    $"Localization keys differ. English-only: {string.Join(", ", englishKeys.Except(persianKeys))}; " +
                    $"Persian-only: {string.Join(", ", persianKeys.Except(englishKeys))}.");
                foreach (var key in englishKeys.Where(key =>
                             key.StartsWith("ComposerApproval", StringComparison.Ordinal) ||
                             key.StartsWith("QuickSetup", StringComparison.Ordinal) ||
                             string.Equals(key, "ComposerConfirmAndSave", StringComparison.Ordinal)))
                {
                    Assert.False(string.IsNullOrWhiteSpace(english[key]?.ToString()));
                    Assert.False(string.IsNullOrWhiteSpace(persian[key]?.ToString()));
                }
            }
            finally
            {
                application.Shutdown();
            }
        });

    private static MainViewModel CreateViewModel(bool previewEnabled, bool workflowEnabled) => new(
        new SuccessfulAgentClient(),
        new AgentProcessLauncher(),
        new JsonKeyboardLayoutRepository(),
        automationComposerPreviewEnabled: previewEnabled,
        localAutomationWorkflowEnabled: workflowEnabled);

    private static SmartActionLabView CreateMeasuredView(MainViewModel viewModel)
    {
        var view = new SmartActionLabView
        {
            DataContext = viewModel,
        };
        view.Measure(new Size(1440, 900));
        view.Arrange(new Rect(0, 0, 1440, 900));
        view.UpdateLayout();
        return view;
    }

    private static T Require<T>(FrameworkElement root, string name)
        where T : FrameworkElement =>
        Assert.IsAssignableFrom<T>(root.FindName(name));

    private static ResourceDictionary LoadDictionary(string path) => new()
    {
        Source = new Uri(
            $"/KeyDeckStudio.App;component/{path}",
            UriKind.Relative),
    };

    private static HashSet<string> Keys(ResourceDictionary dictionary) =>
        dictionary.Keys
            .Cast<object>()
            .Select(key => key.ToString() ?? string.Empty)
            .ToHashSet(StringComparer.Ordinal);

    private static Task RunOnStaThreadAsync(Action action)
    {
        var completion = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private sealed class SuccessfulAgentClient : IAgentClient
    {
        public Task<AgentResponse> SendAsync(
            AgentRequest request,
            CancellationToken cancellationToken,
            TimeSpan? timeoutOverride = null) =>
            Task.FromResult(AgentResponse.CreateSuccess(request.RequestId));
    }
}
