using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KeyDeckStudio.App.ViewModels;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App;

internal static class UiSmokeVerifier
{
    internal readonly record struct AgentReconnectCheckpoint(
        string DeviceId,
        long SelectionAttemptCount,
        string ModeText,
        long ModeRequestCount,
        long CaptureRequestCount,
        Guid? BindingId,
        long BindingMutationRequestCount,
        string? DeviceNickname,
        string DeviceLayoutId,
        long DeviceSettingsMutationRequestCount,
        long DeviceScanRequestCount,
        long IdentificationSessionCount);

    internal static void VerifyMinimumLayoutAndFocus(MainWindow window, FrameworkElement designerView)
    {
        if (window.ActualWidth < window.MinWidth || window.ActualHeight < window.MinHeight)
        {
            throw new InvalidOperationException("The main window did not honor its minimum layout size.");
        }

        if (!designerView.IsVisible || designerView.ActualWidth <= 0 || designerView.ActualHeight <= 0)
        {
            throw new InvalidOperationException("Keyboard Designer has no visible layout area.");
        }

        var controls = EnumerateVisualChildren<Control>(designerView).ToArray();
        RequireTabStop<Button>(controls, "button");
        RequireTabStop<ComboBox>(controls, "combo box");
        RequireTabStop<TextBox>(controls, "text box");
        VerifyButtonFocusTemplate(window);

        var textContrast = Contrast(
            (Color)window.FindResource("TextColor"),
            (Color)window.FindResource("WindowColor"));
        var mutedContrast = Contrast(
            (Color)window.FindResource("MutedTextColor"),
            (Color)window.FindResource("WindowColor"));
        var focusContrast = Contrast(
            (Color)window.FindResource("AccentColor"),
            (Color)window.FindResource("SurfaceRaisedColor"));
        if (textContrast < 4.5 || mutedContrast < 4.5 || focusContrast < 3.0)
        {
            throw new InvalidOperationException(
                $"Dark-theme contrast is below the required threshold: " +
                $"text={textContrast:F2}, muted={mutedContrast:F2}, focus={focusContrast:F2}.");
        }
    }

    internal static void VerifyPhysicalCanvasDirection(FrameworkElement designerView)
    {
        if (designerView.FlowDirection != FlowDirection.LeftToRight)
        {
            throw new InvalidOperationException(
                "The physical keyboard canvas must remain left-to-right in the Persian interface.");
        }
    }

    internal static void VerifyResponsiveDesignerLayout(
        MainWindow window,
        FrameworkElement designerView,
        double requestedWidth,
        double requestedHeight)
    {
        if (Math.Abs(window.ActualWidth - requestedWidth) > 1 ||
            Math.Abs(window.ActualHeight - requestedHeight) > 1)
        {
            throw new InvalidOperationException(
                $"Responsive smoke size was not applied: requested={requestedWidth}x{requestedHeight}, " +
                $"actual={window.ActualWidth:F0}x{window.ActualHeight:F0}.");
        }

        var topToolbar = RequireNamedElement<Border>(designerView, "DesignerTopToolbar");
        var toolbarActions = RequireNamedElement<StackPanel>(designerView, "ToolbarActions");
        var deviceCard = RequireNamedElement<Border>(designerView, "PhysicalDeviceCard");
        var deviceList = RequireNamedElement<ListBox>(designerView, "PhysicalDeviceList");
        var keyboardCard = RequireNamedElement<Border>(designerView, "KeyboardCanvasCard");
        var keyboardScroller = RequireNamedElement<ScrollViewer>(designerView, "KeyboardScroller");
        var bindingCard = RequireNamedElement<Border>(designerView, "BindingEditorCard");
        var bindingScroller = RequireNamedElement<ScrollViewer>(designerView, "BindingEditorScroller");
        var statusBar = RequireNamedElement<Border>(designerView, "DesignerStatusBar");

        VerifyContained(designerView, topToolbar, "top toolbar");
        VerifyContained(designerView, deviceCard, "device card");
        VerifyContained(designerView, keyboardCard, "keyboard canvas card");
        VerifyContained(designerView, bindingCard, "binding editor card");
        VerifyContained(designerView, statusBar, "designer status bar");
        VerifyContained(topToolbar, toolbarActions, "toolbar actions");

        if (deviceList.ActualHeight <= 0 ||
            keyboardScroller.ViewportWidth <= 0 || keyboardScroller.ViewportHeight <= 0 ||
            bindingScroller.ViewportWidth <= 0 || bindingScroller.ViewportHeight <= 0)
        {
            throw new InvalidOperationException(
                $"Keyboard Designer contains an unreachable pane at {requestedWidth}x{requestedHeight}.");
        }
    }

    internal static async Task VerifyKeyboardNavigationAsync(FrameworkElement designerView)
    {
        var layoutPicker = RequireNamedElement<ComboBox>(designerView, "LayoutPicker");
        var deviceCard = RequireNamedElement<Border>(designerView, "PhysicalDeviceCard");
        var deviceList = RequireNamedElement<ListBox>(designerView, "PhysicalDeviceList");
        var keyboardScroller = RequireNamedElement<ScrollViewer>(designerView, "KeyboardScroller");
        var bindingScroller = RequireNamedElement<ScrollViewer>(designerView, "BindingEditorScroller");
        var triggerPicker = RequireNamedElement<ComboBox>(designerView, "TriggerPicker");
        var configuredStops = new Control[]
        {
            deviceList,
            RequireNamedElement<Button>(designerView, "SaveNotepadButton"),
            RequireNamedElement<Button>(designerView, "AssignTextButton"),
            RequireNamedElement<Button>(designerView, "SaveSequenceButton"),
            triggerPicker,
            RequireNamedElement<Button>(designerView, "DeleteBindingButton"),
            RequireNamedElement<Button>(designerView, "CaptureFirstKeyButton"),
        };
        foreach (var control in configuredStops)
        {
            VerifyConfiguredTabStop(control);
        }

        var keyButtons = EnumerateVisualChildren<Button>(keyboardScroller).ToArray();
        if (keyButtons.Length == 0)
        {
            throw new InvalidOperationException(
                "Keyboard navigation smoke ran before the physical keycaps were loaded.");
        }

        keyboardScroller.ScrollToHome();
        await RefreshLayoutAsync(designerView);
        if (!keyButtons[^1].Focus())
        {
            throw new InvalidOperationException("The last physical keycap could not receive keyboard focus.");
        }

        await RefreshLayoutAsync(designerView);
        VerifyWithinViewport(keyboardScroller, keyButtons[^1], "focused physical keycap");

        bindingScroller.ScrollToTop();
        await RefreshLayoutAsync(designerView);
        if (!triggerPicker.Focus())
        {
            throw new InvalidOperationException("The binding trigger picker could not receive keyboard focus.");
        }

        await RefreshLayoutAsync(designerView);
        VerifyWithinViewport(bindingScroller, triggerPicker, "focused binding trigger picker");

        if (!layoutPicker.Focus())
        {
            throw new InvalidOperationException("Keyboard Designer could not start tab traversal.");
        }

        var reachedDevicePanel = false;
        var reachedKeyboardCanvas = false;
        var reachedBindingEditor = false;
        for (var step = 0; step < 512; step++)
        {
            if (Keyboard.FocusedElement is not DependencyObject focused ||
                !IsDescendantOrSelf(designerView, focused))
            {
                break;
            }

            reachedDevicePanel |= IsDescendantOrSelf(deviceCard, focused);
            reachedKeyboardCanvas |= IsDescendantOrSelf(keyboardScroller, focused);
            reachedBindingEditor |= IsDescendantOrSelf(bindingScroller, focused);
            if (reachedDevicePanel && reachedKeyboardCanvas && reachedBindingEditor)
            {
                break;
            }

            if (Keyboard.FocusedElement is not UIElement current ||
                !current.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)))
            {
                break;
            }

            await RefreshLayoutAsync(designerView);
        }

        if (!reachedDevicePanel || !reachedKeyboardCanvas || !reachedBindingEditor)
        {
            throw new InvalidOperationException(
                "Tab traversal did not reach the device panel, keyboard canvas, and binding editor.");
        }
    }

    internal static async Task VerifyScreenReaderSemanticsAsync(
        MainWindow window,
        FrameworkElement designerView)
    {
        VerifyAutomationName(
            RequireNamedElement<TextBlock>(window, "AgentConnectionStatusText"),
            window,
            "AgentConnectionStatus");
        VerifyAutomationName(
            RequireNamedElement<ComboBox>(designerView, "LayoutPicker"),
            designerView,
            "LayoutLabel");
        VerifyAutomationName(
            RequireNamedElement<Slider>(designerView, "ZoomSlider"),
            designerView,
            "ZoomLabel");
        VerifyAutomationName(
            RequireNamedElement<ListBox>(designerView, "PhysicalDeviceList"),
            designerView,
            "PhysicalDevice");
        VerifyAutomationName(
            RequireNamedElement<TextBox>(designerView, "SelectedActionText"),
            designerView,
            "ActionLabel");
        VerifyAutomationName(
            RequireNamedElement<TextBox>(designerView, "SequenceDelayTextBox"),
            designerView,
            "DelayLabel");
        VerifyAutomationName(
            RequireNamedElement<ComboBox>(designerView, "TriggerPicker"),
            designerView,
            "TriggerLabel");

        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(window, "AgentConnectionStatusText"),
            window,
            "AgentConnectionStatus");
        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(designerView, "DeviceIdentificationStatusText"),
            designerView,
            "DeviceIdentificationStatus");
        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(designerView, "DeviceSelectionStatusText"),
            designerView,
            "DeviceSelectionStatus");
        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(designerView, "CaptureStatusText"),
            designerView,
            "CaptureStatus");
        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(designerView, "SequenceStatusText"),
            designerView,
            "SequenceStatus");
        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(designerView, "BindingStatusText"),
            designerView,
            "BindingStatus");
        VerifyLiveRegion(
            RequireNamedElement<TextBlock>(designerView, "DesignerStatusText"),
            designerView,
            "DesignerStatus");

        var keyboardScroller = RequireNamedElement<ScrollViewer>(designerView, "KeyboardScroller");
        var keyButton = EnumerateVisualChildren<Button>(keyboardScroller).FirstOrDefault();
        if (keyButton?.DataContext is not KeyboardKeyViewModel key ||
            !string.Equals(AutomationProperties.GetName(keyButton), key.Label, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Physical keycaps must expose only their key label as the automation name.");
        }

        if (designerView.DataContext is not MainViewModel viewModel)
        {
            throw new InvalidOperationException("Keyboard Designer has no initialized view model.");
        }

        viewModel.AddSequenceNotepadCommand.Execute(null);
        try
        {
            await RefreshLayoutAsync(designerView);
            var sequenceSteps = RequireNamedElement<ItemsControl>(designerView, "SequenceStepsList");
            var expectedRemoveName = RequireResourceText(designerView, "RemoveSequenceStep");
            var removeButton = EnumerateVisualChildren<Button>(sequenceSteps).FirstOrDefault(button =>
                string.Equals(
                    AutomationProperties.GetName(button),
                    expectedRemoveName,
                    StringComparison.Ordinal));
            if (removeButton is null)
            {
                throw new InvalidOperationException(
                    "The icon-only sequence remove button has no meaningful automation name.");
            }
        }
        finally
        {
            viewModel.ClearSequenceCommand.Execute(null);
            await RefreshLayoutAsync(designerView);
        }
    }

    internal static async Task VerifyLocalizationParityAsync(
        MainWindow window,
        FrameworkElement designerView)
    {
        var english = LoadLanguageDictionary("Resources/Strings.en-US.xaml");
        var persian = LoadLanguageDictionary("Resources/Strings.fa-IR.xaml");
        var englishKeys = english.Keys.Cast<object>().Select(key => key.ToString()).ToHashSet(StringComparer.Ordinal);
        var persianKeys = persian.Keys.Cast<object>().Select(key => key.ToString()).ToHashSet(StringComparer.Ordinal);
        if (!englishKeys.SetEquals(persianKeys))
        {
            var missingFromPersian = englishKeys.Except(persianKeys).Order(StringComparer.Ordinal);
            var missingFromEnglish = persianKeys.Except(englishKeys).Order(StringComparer.Ordinal);
            throw new InvalidOperationException(
                $"Localization resource keys differ. Missing from Persian: {string.Join(", ", missingFromPersian)}; " +
                $"missing from English: {string.Join(", ", missingFromEnglish)}.");
        }

        if (designerView.DataContext is not MainViewModel viewModel)
        {
            throw new InvalidOperationException("Keyboard Designer has no initialized view model.");
        }

        var layoutPicker = RequireNamedElement<ComboBox>(designerView, "LayoutPicker");
        var triggerPicker = RequireNamedElement<ComboBox>(designerView, "TriggerPicker");
        viewModel.AddSequenceNotepadCommand.Execute(null);
        var englishStep = viewModel.SequenceSteps.Single().DisplayText;
        try
        {
            viewModel.ToggleLanguageCommand.Execute(null);
            await RefreshLayoutAsync(designerView);
            if (window.FlowDirection != FlowDirection.RightToLeft ||
                designerView.FlowDirection != FlowDirection.LeftToRight)
            {
                throw new InvalidOperationException(
                    "Persian language switching did not preserve the physical canvas direction.");
            }

            VerifyAutomationName(layoutPicker, RequireDictionaryText(persian, "LayoutLabel"));
            VerifyAutomationName(triggerPicker, RequireDictionaryText(persian, "TriggerLabel"));
            var persianStep = viewModel.SequenceSteps.Single().DisplayText;
            if (string.Equals(englishStep, persianStep, StringComparison.Ordinal) ||
                !persianStep.Contains("باز کردن", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Existing sequence steps were not refreshed for the Persian interface.");
            }
        }
        finally
        {
            if (window.FlowDirection == FlowDirection.RightToLeft)
            {
                viewModel.ToggleLanguageCommand.Execute(null);
                await RefreshLayoutAsync(designerView);
            }

            viewModel.ClearSequenceCommand.Execute(null);
        }

        if (window.FlowDirection != FlowDirection.LeftToRight)
        {
            throw new InvalidOperationException("Localization smoke did not restore the English interface.");
        }

        VerifyAutomationName(layoutPicker, RequireDictionaryText(english, "LayoutLabel"));
        VerifyAutomationName(triggerPicker, RequireDictionaryText(english, "TriggerLabel"));
    }

    internal static async Task VerifyDeviceSelectionFeedbackAsync(FrameworkElement designerView)
    {
        if (designerView.DataContext is not MainViewModel viewModel)
        {
            throw new InvalidOperationException("Keyboard Designer has no initialized view model.");
        }

        var candidate = viewModel.Devices.FirstOrDefault(device => device.IsConnected && !device.IsAuxiliary) ??
            viewModel.Devices.FirstOrDefault(device => device.IsConnected);
        if (candidate is null)
        {
            return;
        }

        if (!viewModel.HasConfirmedSelectedDevice ||
            !string.Equals(viewModel.SelectedDevice?.Id, candidate.Id, StringComparison.Ordinal))
        {
            viewModel.SelectedDevice = candidate;
            VerifyPendingDeviceSelection(viewModel);
            await WaitForDeviceSelectionAsync(viewModel, expectConfirmation: true, designerView);
        }

        var confirmedId = viewModel.SelectedDevice?.Id;
        if (!viewModel.HasConfirmedSelectedDevice || string.IsNullOrWhiteSpace(confirmedId) ||
            !viewModel.RenameDeviceCommand.CanExecute(null) ||
            !viewModel.AssignLayoutCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "Agent-confirmed device selection did not enable its dependent controls.");
        }

        viewModel.SelectedDevice = new DeviceViewModel(new DeviceDto(
            "ui-smoke-unreported-device",
            "Unavailable smoke keyboard",
            Nickname: null,
            LayoutId: "standalone-numpad",
            VendorId: 0,
            ProductId: 0,
            SerialNumber: null,
            KeyboardType: "Windows keyboard",
            LastSeen: DateTimeOffset.UtcNow,
            IsConnected: true));
        VerifyPendingDeviceSelection(viewModel);
        await WaitForDeviceSelectionAsync(viewModel, expectConfirmation: false, designerView);
        if (!viewModel.HasConfirmedSelectedDevice ||
            !string.Equals(viewModel.SelectedDevice?.Id, confirmedId, StringComparison.Ordinal) ||
            !viewModel.DeviceSelectionStatusText.Contains("failed", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Failed device selection did not restore the last Agent-confirmed device.");
        }
    }

    internal static async Task<AgentReconnectCheckpoint> PrepareAgentReconnectStateAsync(
        FrameworkElement designerView)
    {
        if (designerView.DataContext is not MainViewModel viewModel)
        {
            throw new InvalidOperationException("Keyboard Designer has no initialized view model.");
        }

        DeviceViewModel? candidate = null;
        for (var attempt = 0; attempt < 60 && candidate is null; attempt++)
        {
            candidate = viewModel.Devices.FirstOrDefault(device => device.IsConnected && !device.IsAuxiliary) ??
                viewModel.Devices.FirstOrDefault(device => device.IsConnected);
            if (candidate is null)
            {
                await Task.Delay(100);
                await RefreshLayoutAsync(designerView);
            }
        }

        if (candidate is null)
        {
            throw new InvalidOperationException("Reconnect smoke requires one Agent-reported keyboard.");
        }
        if (!viewModel.HasConfirmedSelectedDevice ||
            !string.Equals(viewModel.SelectedDevice?.Id, candidate.Id, StringComparison.Ordinal))
        {
            viewModel.SelectedDevice = candidate;
            VerifyPendingDeviceSelection(viewModel);
            await WaitForDeviceSelectionAsync(viewModel, expectConfirmation: true, designerView);
        }

        if (!viewModel.HasConfirmedSelectedDevice || !viewModel.StartCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "Reconnect smoke could not establish an Agent-confirmed device selection.");
        }

        return new AgentReconnectCheckpoint(
            candidate.Id,
            viewModel.DeviceSelectionAttemptCount,
            viewModel.CurrentModeText,
            viewModel.ModeChangeRequestCount,
            viewModel.CaptureCommandRequestCount,
            BindingId: null,
            BindingMutationRequestCount: viewModel.BindingMutationRequestCount,
            DeviceNickname: candidate.Nickname,
            DeviceLayoutId: candidate.LayoutId,
            DeviceSettingsMutationRequestCount: viewModel.DeviceSettingsMutationRequestCount,
            DeviceScanRequestCount: viewModel.DeviceScanRequestCount,
            IdentificationSessionCount: viewModel.IdentificationSessionCount);
    }

    internal static async Task PrepareAppCloseLifecycleAsync(FrameworkElement designerView)
    {
        _ = await PrepareAgentReconnectStateAsync(designerView);
        var viewModel = (MainViewModel)designerView.DataContext;
        viewModel.RefreshCommand.Execute(null);
        if (viewModel.RefreshCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "App-close smoke could not establish an in-flight Agent refresh.");
        }
    }

    internal static void VerifyAgentDisconnectedState(
        MainViewModel viewModel,
        AgentReconnectCheckpoint checkpoint)
    {
        if (viewModel.IsAgentAvailable || viewModel.IsDeviceSelectionPending ||
            viewModel.HasConfirmedSelectedDevice ||
            viewModel.DeviceSelectionAttemptCount != checkpoint.SelectionAttemptCount ||
            viewModel.ModeChangeRequestCount != checkpoint.ModeRequestCount ||
            viewModel.CaptureCommandRequestCount != checkpoint.CaptureRequestCount ||
            viewModel.BindingMutationRequestCount != checkpoint.BindingMutationRequestCount ||
            viewModel.DeviceSettingsMutationRequestCount != checkpoint.DeviceSettingsMutationRequestCount ||
            viewModel.DeviceScanRequestCount != checkpoint.DeviceScanRequestCount ||
            viewModel.IdentificationSessionCount != checkpoint.IdentificationSessionCount ||
            viewModel.IsDeviceScanPending || viewModel.IsIdentifyingDevice ||
            checkpoint.BindingId is not { } bindingId ||
            viewModel.Bindings.All(binding => binding.Id != bindingId) ||
            !string.Equals(viewModel.SelectedDevice?.Nickname, checkpoint.DeviceNickname, StringComparison.Ordinal) ||
            !string.Equals(viewModel.SelectedDevice?.LayoutId, checkpoint.DeviceLayoutId, StringComparison.Ordinal) ||
            !string.Equals(viewModel.CurrentModeText, checkpoint.ModeText, StringComparison.Ordinal) ||
            !viewModel.CaptureCountdownText.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
            !viewModel.DeviceSelectionStatusText.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
            viewModel.EnableCommand.CanExecute(null) ||
            viewModel.PauseCommand.CanExecute(null) ||
            viewModel.DisableCommand.CanExecute(null) ||
            viewModel.StartCaptureCommand.CanExecute(null) ||
            viewModel.CancelCaptureCommand.CanExecute(null) ||
            viewModel.SaveVisualBindingCommand.CanExecute(null) ||
            viewModel.DeleteVisualBindingCommand.CanExecute(null) ||
            viewModel.DeleteBindingCommand.CanExecute(viewModel.Bindings.FirstOrDefault()) ||
            viewModel.RenameDeviceCommand.CanExecute(null) ||
            viewModel.AssignLayoutCommand.CanExecute(null) ||
            viewModel.RefreshCommand.CanExecute(null) ||
            viewModel.IdentifyDeviceCommand.CanExecute(null) ||
            viewModel.SelectDeviceCardCommand.CanExecute(viewModel.SelectedDevice))
        {
            throw new InvalidOperationException(
                "Keyboard Designer did not fail closed after the Agent disconnected.");
        }
    }

    internal static void VerifyAgentReconnectedState(
        MainViewModel viewModel,
        AgentReconnectCheckpoint checkpoint)
    {
        if (!viewModel.IsAgentAvailable || viewModel.IsDeviceSelectionPending ||
            !viewModel.HasConfirmedSelectedDevice ||
            !string.Equals(viewModel.SelectedDevice?.Id, checkpoint.DeviceId, StringComparison.Ordinal) ||
            viewModel.DeviceSelectionAttemptCount != checkpoint.SelectionAttemptCount ||
            viewModel.ModeChangeRequestCount != checkpoint.ModeRequestCount ||
            viewModel.CaptureCommandRequestCount != checkpoint.CaptureRequestCount ||
            viewModel.BindingMutationRequestCount != checkpoint.BindingMutationRequestCount ||
            viewModel.DeviceSettingsMutationRequestCount != checkpoint.DeviceSettingsMutationRequestCount ||
            viewModel.DeviceScanRequestCount != checkpoint.DeviceScanRequestCount ||
            viewModel.IdentificationSessionCount != checkpoint.IdentificationSessionCount ||
            viewModel.IsDeviceScanPending || viewModel.IsIdentifyingDevice ||
            checkpoint.BindingId is not { } bindingId ||
            viewModel.Bindings.Count(binding => binding.Id == bindingId) != 1 ||
            !string.Equals(viewModel.SelectedDevice?.Nickname, checkpoint.DeviceNickname, StringComparison.Ordinal) ||
            !string.Equals(viewModel.SelectedDevice?.LayoutId, checkpoint.DeviceLayoutId, StringComparison.Ordinal) ||
            !viewModel.DeviceSelectionStatusText.Contains("confirmed", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(viewModel.RecentErrorText, "None", StringComparison.Ordinal) ||
            viewModel.IsCaptureActive ||
            !viewModel.StartCaptureCommand.CanExecute(null) ||
            viewModel.CancelCaptureCommand.CanExecute(null) ||
            !viewModel.CaptureCountdownText.Contains("idle", StringComparison.OrdinalIgnoreCase) ||
            !viewModel.DeleteBindingCommand.CanExecute(
                viewModel.Bindings.First(binding => binding.Id == bindingId)) ||
            !viewModel.RenameDeviceCommand.CanExecute(null) ||
            !viewModel.AssignLayoutCommand.CanExecute(null) ||
            !viewModel.RefreshCommand.CanExecute(null) ||
            !viewModel.IdentifyDeviceCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "Keyboard Designer did not restore its confirmed state after Agent reconnect.");
        }
    }

    internal static AgentReconnectCheckpoint PrepareIdentificationForReconnect(
        FrameworkElement root,
        AgentReconnectCheckpoint checkpoint)
    {
        var viewModel = (MainViewModel)root.DataContext;
        if (!viewModel.IdentifyDeviceCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Reconnect smoke could not start device identification.");
        }

        viewModel.IdentifyDeviceCommand.Execute(null);
        if (!viewModel.IsIdentifyingDevice || viewModel.IdentifyDeviceCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Reconnect smoke did not establish one identification session.");
        }

        return checkpoint with { IdentificationSessionCount = viewModel.IdentificationSessionCount };
    }

    internal static async Task VerifyScanIdentifyLifecycleAsync(FrameworkElement root)
    {
        _ = await PrepareAgentReconnectStateAsync(root);
        var viewModel = (MainViewModel)root.DataContext;
        var selected = viewModel.SelectedDevice ??
            throw new InvalidOperationException("Scan lifecycle smoke requires one selected device.");
        var scanCount = viewModel.DeviceScanRequestCount;

        viewModel.RefreshCommand.Execute(null);
        if (!viewModel.IsDeviceScanPending || viewModel.RefreshCommand.CanExecute(null) ||
            viewModel.IdentifyDeviceCommand.CanExecute(null) ||
            viewModel.SelectDeviceCardCommand.CanExecute(selected))
        {
            throw new InvalidOperationException("Scan did not fail closed before its Agent response.");
        }

        viewModel.RefreshCommand.Execute(null);
        viewModel.IdentifyDeviceCommand.Execute(null);
        viewModel.SelectDeviceCardCommand.Execute(selected);
        if (viewModel.DeviceScanRequestCount != scanCount + 1 || viewModel.IsIdentifyingDevice)
        {
            throw new InvalidOperationException("Rapid scan/identify input queued or consumed stale state.");
        }

        for (var attempt = 0; attempt < 60 && viewModel.IsDeviceScanPending; attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsDeviceScanPending || viewModel.DeviceScanRequestCount != scanCount + 1 ||
            !viewModel.HasConfirmedSelectedDevice || !viewModel.RefreshCommand.CanExecute(null) ||
            !viewModel.IdentifyDeviceCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Agent-confirmed scan did not restore authoritative state.");
        }

        var sessionCount = viewModel.IdentificationSessionCount;
        viewModel.IdentifyDeviceCommand.Execute(null);
        if (!viewModel.IsIdentifyingDevice ||
            viewModel.IdentificationSessionCount != sessionCount + 1 ||
            viewModel.IdentifyDeviceCommand.CanExecute(null) ||
            viewModel.RefreshCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Identification did not start as one bounded session.");
        }

        viewModel.IdentifyDeviceCommand.Execute(null);
        viewModel.IdentifyDeviceCardCommand.Execute(selected);
        if (viewModel.IdentificationSessionCount != sessionCount + 1)
        {
            throw new InvalidOperationException("Repeated identification input restarted the active session.");
        }

        viewModel.ExpireDeviceIdentificationForSmokeTest();
        for (var attempt = 0; attempt < 60 && viewModel.IsIdentifyingDevice; attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsIdentifyingDevice ||
            viewModel.IdentificationSessionCount != sessionCount + 1 ||
            !viewModel.IdentifyDeviceCommand.CanExecute(null) ||
            !viewModel.RefreshCommand.CanExecute(null) ||
            !viewModel.DeviceIdentificationText.Contains("No key", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Identification timeout did not restore a clear idle state.");
        }
    }

    internal static async Task<AgentReconnectCheckpoint> PrepareDeviceSettingsForReconnectAsync(
        FrameworkElement root,
        AgentReconnectCheckpoint checkpoint)
    {
        var viewModel = (MainViewModel)root.DataContext;
        var settings = await MutateDeviceSettingsAndVerifyAsync(viewModel, root);
        return checkpoint with
        {
            DeviceNickname = settings.Nickname,
            DeviceLayoutId = settings.LayoutId,
            DeviceSettingsMutationRequestCount = viewModel.DeviceSettingsMutationRequestCount,
        };
    }

    internal static async Task VerifyDeviceSettingsMutationHandshakeAsync(FrameworkElement root)
    {
        _ = await PrepareAgentReconnectStateAsync(root);
        var viewModel = (MainViewModel)root.DataContext;
        _ = await MutateDeviceSettingsAndVerifyAsync(viewModel, root);
    }

    private static async Task<(string Nickname, string LayoutId)> MutateDeviceSettingsAndVerifyAsync(
        MainViewModel viewModel,
        FrameworkElement root)
    {
        var device = viewModel.SelectedDevice ??
            throw new InvalidOperationException("Device-settings smoke requires a selected device.");
        const string nickname = "Handshake smoke keyboard";
        var requestCount = viewModel.DeviceSettingsMutationRequestCount;
        device.Nickname = new string('x', 65);
        if (viewModel.RenameDeviceCommand.CanExecute(null))
        {
            throw new InvalidOperationException("An invalid nickname remained actionable.");
        }

        viewModel.RenameDeviceCommand.Execute(null);
        if (viewModel.DeviceSettingsMutationRequestCount != requestCount)
        {
            throw new InvalidOperationException("An invalid nickname reached the Agent.");
        }

        device.Nickname = nickname;
        if (!viewModel.RenameDeviceCommand.CanExecute(null) ||
            !viewModel.AssignLayoutCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Device-settings commands were unavailable after confirmed selection.");
        }

        viewModel.RenameDeviceCommand.Execute(null);
        if (!viewModel.IsDeviceSettingsMutationPending ||
            viewModel.RenameDeviceCommand.CanExecute(null) ||
            viewModel.AssignLayoutCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Device-settings commands did not lock together while rename was pending.");
        }

        viewModel.RenameDeviceCommand.Execute(null);
        viewModel.AssignLayoutCommand.Execute(null);
        if (viewModel.DeviceSettingsMutationRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid rename/layout clicks queued more than one mutation.");
        }

        for (var attempt = 0; attempt < 60 && viewModel.IsDeviceSettingsMutationPending; attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsDeviceSettingsMutationPending ||
            viewModel.DeviceSettingsMutationRequestCount != requestCount + 1 ||
            !string.Equals(viewModel.SelectedDevice?.Nickname, nickname, StringComparison.Ordinal) ||
            !viewModel.RenameDeviceCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Agent-confirmed rename did not restore authoritative command state.");
        }

        var layout = viewModel.KeyboardLayouts.FirstOrDefault(candidate =>
            !string.Equals(candidate.Id, device.LayoutId, StringComparison.Ordinal)) ??
            throw new InvalidOperationException("Device-settings smoke requires an alternate layout.");
        viewModel.SelectedLayout = layout;
        requestCount = viewModel.DeviceSettingsMutationRequestCount;
        viewModel.AssignLayoutCommand.Execute(null);
        if (!viewModel.IsDeviceSettingsMutationPending ||
            viewModel.RenameDeviceCommand.CanExecute(null) ||
            viewModel.AssignLayoutCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Device-settings commands did not lock together while layout was pending.");
        }

        viewModel.AssignLayoutCommand.Execute(null);
        viewModel.RenameDeviceCommand.Execute(null);
        if (viewModel.DeviceSettingsMutationRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid layout/rename clicks queued more than one mutation.");
        }

        for (var attempt = 0;
             attempt < 60 && (viewModel.IsDeviceSettingsMutationPending ||
                              !string.Equals(viewModel.SelectedDevice?.LayoutId, layout.Id, StringComparison.Ordinal));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsDeviceSettingsMutationPending ||
            viewModel.DeviceSettingsMutationRequestCount != requestCount + 1 ||
            !string.Equals(viewModel.SelectedDevice?.LayoutId, layout.Id, StringComparison.Ordinal) ||
            !viewModel.RenameDeviceCommand.CanExecute(null) ||
            !viewModel.AssignLayoutCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Agent-confirmed layout did not restore authoritative command state.");
        }

        return (nickname, layout.Id);
    }

    internal static async Task<AgentReconnectCheckpoint> PrepareBindingForReconnectAsync(
        FrameworkElement root,
        AgentReconnectCheckpoint checkpoint)
    {
        var viewModel = (MainViewModel)root.DataContext;
        var bindingId = await SaveBindingAndVerifyPendingAsync(viewModel, root);
        return checkpoint with
        {
            BindingId = bindingId,
            BindingMutationRequestCount = viewModel.BindingMutationRequestCount,
        };
    }

    internal static async Task VerifyBindingMutationHandshakeAsync(FrameworkElement root)
    {
        _ = await PrepareAgentReconnectStateAsync(root);
        var viewModel = (MainViewModel)root.DataContext;
        var bindingId = await SaveBindingAndVerifyPendingAsync(viewModel, root);
        var binding = viewModel.Bindings.Single(candidate => candidate.Id == bindingId);
        var requestCount = viewModel.BindingMutationRequestCount;

        viewModel.DeleteBindingCommand.Execute(binding);
        if (!viewModel.IsBindingMutationPending ||
            viewModel.SaveVisualBindingCommand.CanExecute(null) ||
            viewModel.SaveApplicationBindingCommand.CanExecute(null) ||
            viewModel.DeleteBindingCommand.CanExecute(binding) ||
            viewModel.DeleteVisualBindingCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Binding mutation commands did not lock together while delete was pending.");
        }

        viewModel.DeleteBindingCommand.Execute(binding);
        viewModel.SaveVisualBindingCommand.Execute(null);
        if (viewModel.BindingMutationRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid binding delete/save clicks queued a stale mutation.");
        }

        for (var attempt = 0;
             attempt < 60 && (viewModel.IsBindingMutationPending ||
                              viewModel.Bindings.Any(candidate => candidate.Id == bindingId));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsBindingMutationPending ||
            viewModel.BindingMutationRequestCount != requestCount + 1 ||
            viewModel.Bindings.Any(candidate => candidate.Id == bindingId) ||
            !viewModel.SaveVisualBindingCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Agent-confirmed binding delete did not restore authoritative state.");
        }
    }

    private static async Task<Guid> SaveBindingAndVerifyPendingAsync(
        MainViewModel viewModel,
        FrameworkElement root)
    {
        for (var attempt = 0; attempt < 60 && viewModel.KeyboardKeys.Count == 0; attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        var key = viewModel.KeyboardKeys.FirstOrDefault() ??
            throw new InvalidOperationException("Binding handshake smoke requires one initialized key.");
        viewModel.SelectKeyboardKeyCommand.Execute(key);
        var requestCount = viewModel.BindingMutationRequestCount;
        var priorIds = viewModel.Bindings.Select(binding => binding.Id).ToHashSet();
        if (!viewModel.SaveVisualBindingCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Binding save was unavailable after confirmed key selection.");
        }

        viewModel.SaveVisualBindingCommand.Execute(null);
        if (!viewModel.IsBindingMutationPending ||
            viewModel.SaveVisualBindingCommand.CanExecute(null) ||
            viewModel.SaveApplicationBindingCommand.CanExecute(null) ||
            viewModel.SaveAudioBindingCommand.CanExecute(null) ||
            viewModel.DeleteBindingCommand.CanExecute(viewModel.Bindings.FirstOrDefault()))
        {
            throw new InvalidOperationException("Binding mutation commands did not fail closed while save was pending.");
        }

        viewModel.SaveVisualBindingCommand.Execute(null);
        viewModel.DeleteVisualBindingCommand.Execute(null);
        if (viewModel.BindingMutationRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid binding save/delete clicks queued more than one mutation.");
        }

        for (var attempt = 0;
             attempt < 60 && (viewModel.IsBindingMutationPending ||
                              viewModel.Bindings.All(binding => priorIds.Contains(binding.Id)));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        var added = viewModel.Bindings.Where(binding => !priorIds.Contains(binding.Id)).ToArray();
        if (viewModel.IsBindingMutationPending ||
            viewModel.BindingMutationRequestCount != requestCount + 1 ||
            added.Length != 1 ||
            !viewModel.DeleteBindingCommand.CanExecute(added[0]))
        {
            throw new InvalidOperationException("Agent-confirmed binding save did not update authoritative state once.");
        }

        return added[0].Id;
    }

    internal static async Task<AgentReconnectCheckpoint> PrepareActiveCaptureForReconnectAsync(
        FrameworkElement root,
        AgentReconnectCheckpoint checkpoint)
    {
        var viewModel = (MainViewModel)root.DataContext;
        await StartCaptureAndVerifyPendingAsync(viewModel, root);
        if (!viewModel.IsCaptureActive || !viewModel.CancelCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Reconnect smoke could not establish active capture.");
        }

        return checkpoint with { CaptureRequestCount = viewModel.CaptureCommandRequestCount };
    }

    internal static async Task VerifyCaptureCommandHandshakeAsync(FrameworkElement root)
    {
        _ = await PrepareAgentReconnectStateAsync(root);
        var viewModel = (MainViewModel)root.DataContext;
        await StartCaptureAndVerifyPendingAsync(viewModel, root);

        var requestCount = viewModel.CaptureCommandRequestCount;
        viewModel.CancelCaptureCommand.Execute(null);
        if (!viewModel.IsCaptureCommandPending ||
            viewModel.StartCaptureCommand.CanExecute(null) ||
            viewModel.CancelCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Capture commands did not lock together while cancel was pending.");
        }

        viewModel.CancelCaptureCommand.Execute(null);
        viewModel.StartCaptureCommand.Execute(null);
        if (viewModel.CaptureCommandRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid capture clicks queued a stale start/cancel request.");
        }

        for (var attempt = 0;
             attempt < 60 && (viewModel.IsCaptureCommandPending || viewModel.IsCaptureActive ||
                              !viewModel.StartCaptureCommand.CanExecute(null));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsCaptureCommandPending || viewModel.IsCaptureActive ||
            viewModel.CaptureCommandRequestCount != requestCount + 1 ||
            !viewModel.StartCaptureCommand.CanExecute(null) ||
            viewModel.CancelCaptureCommand.CanExecute(null) ||
            !viewModel.CaptureCountdownText.Contains("idle", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Agent-confirmed capture cancel did not restore idle state.");
        }
    }

    private static async Task StartCaptureAndVerifyPendingAsync(
        MainViewModel viewModel,
        FrameworkElement root)
    {
        var requestCount = viewModel.CaptureCommandRequestCount;
        if (!viewModel.StartCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Capture start was unavailable after confirmed selection.");
        }

        viewModel.StartCaptureCommand.Execute(null);
        if (!viewModel.IsCaptureCommandPending ||
            viewModel.StartCaptureCommand.CanExecute(null) ||
            viewModel.CancelCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Capture commands did not fail closed while start was pending.");
        }

        viewModel.StartCaptureCommand.Execute(null);
        viewModel.CancelCaptureCommand.Execute(null);
        if (viewModel.CaptureCommandRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid capture start queued more than one Agent request.");
        }

        for (var attempt = 0;
             attempt < 60 && (viewModel.IsCaptureCommandPending || !viewModel.IsCaptureActive ||
                              !viewModel.CancelCaptureCommand.CanExecute(null));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsCaptureCommandPending || !viewModel.IsCaptureActive ||
            viewModel.CaptureCommandRequestCount != requestCount + 1 ||
            viewModel.StartCaptureCommand.CanExecute(null) ||
            !viewModel.CancelCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Agent-confirmed capture start did not become active.");
        }
    }

    internal static async Task VerifyModeCommandHandshakeAsync(FrameworkElement root)
    {
        if (root.DataContext is not MainViewModel viewModel)
        {
            throw new InvalidOperationException("Mode-command smoke has no initialized view model.");
        }

        for (var attempt = 0; attempt < 60 && !viewModel.IsAgentAvailable; attempt++)
        {
            await Task.Delay(100);
            await RefreshLayoutAsync(root);
        }

        if (!viewModel.IsAgentAvailable ||
            !viewModel.EnableCommand.CanExecute(null) ||
            !viewModel.PauseCommand.CanExecute(null) ||
            !viewModel.DisableCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Mode commands were not ready after Agent connection.");
        }

        var requestCount = viewModel.ModeChangeRequestCount;
        viewModel.PauseCommand.Execute(null);
        if (!viewModel.IsModeChangePending ||
            viewModel.EnableCommand.CanExecute(null) ||
            viewModel.PauseCommand.CanExecute(null) ||
            viewModel.DisableCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Mode commands did not lock together while the request was pending.");
        }

        viewModel.DisableCommand.Execute(null);
        viewModel.EnableCommand.Execute(null);
        if (viewModel.ModeChangeRequestCount != requestCount + 1)
        {
            throw new InvalidOperationException("Rapid mode clicks queued contradictory Agent requests.");
        }

        for (var attempt = 0;
             attempt < 60 && (viewModel.IsModeChangePending ||
                              !viewModel.EnableCommand.CanExecute(null) ||
                              !viewModel.PauseCommand.CanExecute(null) ||
                              !viewModel.DisableCommand.CanExecute(null));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(root);
        }

        if (viewModel.IsModeChangePending ||
            viewModel.ModeChangeRequestCount != requestCount + 1 ||
            !string.Equals(viewModel.CurrentModeText, "Paused", StringComparison.Ordinal) ||
            !viewModel.EnableCommand.CanExecute(null) ||
            !viewModel.PauseCommand.CanExecute(null) ||
            !viewModel.DisableCommand.CanExecute(null))
        {
            throw new InvalidOperationException("Agent-confirmed mode did not restore all mode commands.");
        }
    }

    internal static void VerifyColdStartUnavailableState(MainViewModel viewModel)
    {
        if (viewModel.IsAgentAvailable || viewModel.HasConfirmedSelectedDevice ||
            !viewModel.AgentConnectionText.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
            !viewModel.RecentErrorText.Contains("Cannot reach", StringComparison.OrdinalIgnoreCase) ||
            viewModel.EnableCommand.CanExecute(null) ||
            viewModel.StartCaptureCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "Cold-start UI did not expose a complete fail-closed unavailable state.");
        }
    }

    internal static void VerifyColdStartRecoveredState(MainViewModel viewModel)
    {
        if (!viewModel.IsAgentAvailable ||
            !viewModel.AgentConnectionText.Contains("connected", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(viewModel.RecentErrorText, "None", StringComparison.Ordinal) ||
            !viewModel.EnableCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "Cold-start UI retained unavailable state after the Agent recovered.");
        }
    }

    private static void VerifyButtonFocusTemplate(FrameworkElement element)
    {
        var style = (Style)element.FindResource(typeof(Button));
        var template = style.Setters
            .OfType<Setter>()
            .FirstOrDefault(setter => setter.Property == Control.TemplateProperty)?.Value as ControlTemplate;
        var focusTrigger = template?.Triggers
            .OfType<Trigger>()
            .FirstOrDefault(trigger =>
                trigger.Property == UIElement.IsKeyboardFocusedProperty &&
                Equals(trigger.Value, true));
        var hasAccentBorder = focusTrigger?.Setters
            .OfType<Setter>()
            .Any(setter =>
                setter.TargetName == "Border" &&
                setter.Property == Border.BorderBrushProperty) == true;
        var hasThickBorder = focusTrigger?.Setters
            .OfType<Setter>()
            .Any(setter =>
                setter.TargetName == "Border" &&
                setter.Property == Border.BorderThicknessProperty &&
                Equals(setter.Value, new Thickness(2))) == true;
        if (!hasAccentBorder || !hasThickBorder)
        {
            throw new InvalidOperationException("Buttons do not expose the required keyboard-focus border.");
        }
    }

    private static void VerifyConfiguredTabStop(Control control)
    {
        if (!control.Focusable || !KeyboardNavigation.GetIsTabStop(control))
        {
            throw new InvalidOperationException(
                $"Keyboard Designer control '{control.Name}' is not configured as a tab stop.");
        }
    }

    private static void VerifyPendingDeviceSelection(MainViewModel viewModel)
    {
        if (!viewModel.IsDeviceSelectionPending || viewModel.HasConfirmedSelectedDevice ||
            viewModel.RenameDeviceCommand.CanExecute(null) ||
            viewModel.AssignLayoutCommand.CanExecute(null))
        {
            throw new InvalidOperationException(
                "Pending device selection did not fail closed before Agent confirmation.");
        }
    }

    private static async Task WaitForDeviceSelectionAsync(
        MainViewModel viewModel,
        bool expectConfirmation,
        FrameworkElement designerView)
    {
        for (var attempt = 0;
             attempt < 80 && (viewModel.IsDeviceSelectionPending ||
                              (!expectConfirmation && !viewModel.HasConfirmedSelectedDevice));
             attempt++)
        {
            await Task.Delay(50);
            await RefreshLayoutAsync(designerView);
        }

        var reachedExpectedState = expectConfirmation
            ? viewModel.HasConfirmedSelectedDevice
            : viewModel.HasConfirmedSelectedDevice &&
              viewModel.DeviceSelectionStatusText.Contains("failed", StringComparison.OrdinalIgnoreCase);
        if (viewModel.IsDeviceSelectionPending || !reachedExpectedState)
        {
            throw new InvalidOperationException(
                expectConfirmation
                    ? "The Agent did not confirm device selection during the smoke check."
                    : "Rejected device selection did not expose a failed status.");
        }
    }

    private static void VerifyAutomationName(
        FrameworkElement element,
        FrameworkElement resourceOwner,
        string resourceKey)
    {
        var expected = RequireResourceText(resourceOwner, resourceKey);
        if (!string.Equals(AutomationProperties.GetName(element), expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Keyboard Designer element '{element.Name}' has no stable accessible name.");
        }
    }

    private static void VerifyAutomationName(FrameworkElement element, string expected)
    {
        if (!string.Equals(AutomationProperties.GetName(element), expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Keyboard Designer element '{element.Name}' did not update its localized accessible name.");
        }
    }

    private static void VerifyLiveRegion(
        FrameworkElement element,
        FrameworkElement resourceOwner,
        string resourceKey)
    {
        VerifyAutomationName(element, resourceOwner, resourceKey);
        if (AutomationProperties.GetLiveSetting(element) != AutomationLiveSetting.Polite)
        {
            throw new InvalidOperationException(
                $"Keyboard Designer status '{element.Name}' is not a polite live region.");
        }
    }

    private static string RequireResourceText(FrameworkElement owner, string resourceKey)
    {
        if (owner.FindResource(resourceKey) is not string value || string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"UI resource '{resourceKey}' is missing or empty.");
        }

        return value;
    }

    private static ResourceDictionary LoadLanguageDictionary(string source) => new()
    {
        Source = new Uri(source, UriKind.Relative),
    };

    private static string RequireDictionaryText(ResourceDictionary dictionary, string resourceKey)
    {
        if (dictionary[resourceKey] is not string value || string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Localization resource '{resourceKey}' is missing or empty.");
        }

        return value;
    }

    private static async Task RefreshLayoutAsync(FrameworkElement element)
    {
        await element.Dispatcher.InvokeAsync(
            element.UpdateLayout,
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static void VerifyWithinViewport(
        FrameworkElement viewport,
        FrameworkElement element,
        string description)
    {
        var bounds = element.TransformToAncestor(viewport).TransformBounds(
            new Rect(new Point(0, 0), element.RenderSize));
        const double tolerance = 1;
        if (bounds.Right < -tolerance || bounds.Bottom < -tolerance ||
            bounds.Left > viewport.ActualWidth + tolerance ||
            bounds.Top > viewport.ActualHeight + tolerance)
        {
            throw new InvalidOperationException(
                $"Keyboard Designer {description} was not scrolled into view.");
        }
    }

    private static bool IsDescendantOrSelf(DependencyObject ancestor, DependencyObject element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private static TElement RequireNamedElement<TElement>(FrameworkElement root, string name)
        where TElement : FrameworkElement
    {
        if (root.FindName(name) is not TElement element || !element.IsVisible ||
            element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            throw new InvalidOperationException($"Keyboard Designer element '{name}' is not visible or measurable.");
        }

        return element;
    }

    private static void VerifyContained(
        FrameworkElement container,
        FrameworkElement element,
        string description)
    {
        var bounds = element.TransformToAncestor(container).TransformBounds(
            new Rect(new Point(0, 0), element.RenderSize));
        const double tolerance = 1;
        if (bounds.Left < -tolerance || bounds.Top < -tolerance ||
            bounds.Right > container.ActualWidth + tolerance ||
            bounds.Bottom > container.ActualHeight + tolerance)
        {
            throw new InvalidOperationException(
                $"Keyboard Designer {description} is clipped: bounds={bounds}, " +
                $"container={container.ActualWidth:F0}x{container.ActualHeight:F0}.");
        }
    }

    private static void RequireTabStop<TControl>(IEnumerable<Control> controls, string description)
        where TControl : Control
    {
        if (!controls.OfType<TControl>().Any(control =>
                control.Focusable && KeyboardNavigation.GetIsTabStop(control)))
        {
            throw new InvalidOperationException($"Keyboard Designer has no focusable {description} tab stop.");
        }
    }

    private static IEnumerable<T> EnumerateVisualChildren<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in EnumerateVisualChildren<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static double Contrast(Color first, Color second)
    {
        var lighter = Math.Max(Luminance(first), Luminance(second));
        var darker = Math.Min(Luminance(first), Luminance(second));
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(Color color) =>
        (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte component)
    {
        var value = component / 255d;
        return value <= 0.04045
            ? value / 12.92
            : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
