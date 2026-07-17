using System.Collections.ObjectModel;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows;
using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly AgentClient agentClient;
    private readonly AgentProcessLauncher agentLauncher;
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private readonly AsyncRelayCommand saveBindingCommand;
    private readonly AsyncRelayCommand startCaptureCommand;
    private AgentSnapshotDto? snapshot;
    private DeviceViewModel? selectedDevice;
    private string agentConnectionText = "Agent connecting…";
    private string inputStatusText = "Waiting";
    private string currentModeText = "Unknown";
    private string captureSummary = "No key captured.";
    private string diagnosticDeviceText = "None";
    private string lastKeyText = "None";
    private string queueText = "0 pending";
    private string lastActionText = "None";
    private string recentErrorText = "None";
    private string footerText = "Per-device non-exclusive input · no driver · no administrator access";
    private string languageButtonText = "FA";
    private bool isPersian;
    private int isDisposed;

    public MainViewModel(AgentClient agentClient, AgentProcessLauncher agentLauncher)
    {
        this.agentClient = agentClient;
        this.agentLauncher = agentLauncher;

        EnableCommand = new AsyncRelayCommand(_ => SetModeAsync(GlobalOperatingModeDto.Enabled));
        PauseCommand = new AsyncRelayCommand(_ => SetModeAsync(GlobalOperatingModeDto.Paused));
        DisableCommand = new AsyncRelayCommand(_ => SetModeAsync(GlobalOperatingModeDto.Disabled));
        RefreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        startCaptureCommand = new AsyncRelayCommand(
            _ => SendCommandAsync(AgentRequestKind.BeginCapture),
            _ => selectedDevice is not null);
        StartCaptureCommand = startCaptureCommand;
        CancelCaptureCommand = new AsyncRelayCommand(_ => SendCommandAsync(AgentRequestKind.CancelCapture));
        saveBindingCommand = new AsyncRelayCommand(_ => SaveBindingAsync(), _ => snapshot?.CapturedKey is not null);
        SaveBindingCommand = saveBindingCommand;
        DeleteBindingCommand = new AsyncRelayCommand(DeleteBindingAsync, parameter => parameter is BindingViewModel);
        ToggleLanguageCommand = new AsyncRelayCommand(_ => ToggleLanguageAsync());
    }

    public ObservableCollection<DeviceViewModel> Devices { get; } = [];

    public ObservableCollection<BindingViewModel> Bindings { get; } = [];

    public System.Windows.Input.ICommand EnableCommand { get; }

    public System.Windows.Input.ICommand PauseCommand { get; }

    public System.Windows.Input.ICommand DisableCommand { get; }

    public System.Windows.Input.ICommand RefreshCommand { get; }

    public System.Windows.Input.ICommand StartCaptureCommand { get; }

    public System.Windows.Input.ICommand CancelCaptureCommand { get; }

    public System.Windows.Input.ICommand SaveBindingCommand { get; }

    public System.Windows.Input.ICommand DeleteBindingCommand { get; }

    public System.Windows.Input.ICommand ToggleLanguageCommand { get; }

    public DeviceViewModel? SelectedDevice
    {
        get => selectedDevice;
        set
        {
            if (SetProperty(ref selectedDevice, value))
            {
                OnPropertyChanged(nameof(SelectedDeviceDetail));
                startCaptureCommand.RaiseCanExecuteChanged();
                _ = SelectDeviceAsync(value);
            }
        }
    }

    public string SelectedDeviceDetail => selectedDevice?.Detail ?? "Select one physical keyboard.";

    public string AgentConnectionText { get => agentConnectionText; private set => SetProperty(ref agentConnectionText, value); }

    public string InputStatusText { get => inputStatusText; private set => SetProperty(ref inputStatusText, value); }

    public string CurrentModeText { get => currentModeText; private set => SetProperty(ref currentModeText, value); }

    public string CaptureSummary { get => captureSummary; private set => SetProperty(ref captureSummary, value); }

    public string DiagnosticDeviceText { get => diagnosticDeviceText; private set => SetProperty(ref diagnosticDeviceText, value); }

    public string LastKeyText { get => lastKeyText; private set => SetProperty(ref lastKeyText, value); }

    public string QueueText { get => queueText; private set => SetProperty(ref queueText, value); }

    public string LastActionText { get => lastActionText; private set => SetProperty(ref lastActionText, value); }

    public string RecentErrorText { get => recentErrorText; private set => SetProperty(ref recentErrorText, value); }

    public string FooterText { get => footerText; private set => SetProperty(ref footerText, value); }

    public string LanguageButtonText { get => languageButtonText; private set => SetProperty(ref languageButtonText, value); }

    public async Task InitializeAsync()
    {
        try
        {
            if (!await TryRefreshAsync())
            {
                _ = agentLauncher.TryStartBuiltAgent(out var launchError);
                if (launchError is not null)
                {
                    RecentErrorText = launchError;
                }

                for (var attempt = 0; attempt < 20 && !lifetimeCancellation.IsCancellationRequested; attempt++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250), lifetimeCancellation.Token);
                    if (await TryRefreshAsync())
                    {
                        break;
                    }
                }
            }

            if (!lifetimeCancellation.IsCancellationRequested)
            {
                _ = PollAsync(lifetimeCancellation.Token);
            }
        }
        catch (OperationCanceledException) when (lifetimeCancellation.IsCancellationRequested)
        {
            // The window was closed while the Agent connection was starting.
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) == 0)
        {
            lifetimeCancellation.Cancel();
        }
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(750));
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                _ = await TryRefreshAsync();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal App shutdown.
        }
    }

    private async Task RefreshAsync() => _ = await TryRefreshAsync();

    private async Task<bool> TryRefreshAsync()
    {
        try
        {
            var response = await agentClient.SendAsync(
                CreateRequest(AgentRequestKind.GetSnapshot),
                lifetimeCancellation.Token);
            ApplyResponse(response);
            return response.IsSuccess;
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or OperationCanceledException or InvalidDataException or JsonException)
        {
            AgentConnectionText = "Agent unavailable";
            if (!lifetimeCancellation.IsCancellationRequested)
            {
                RecentErrorText = "Cannot reach the local Agent.";
            }

            return false;
        }
    }

    private async Task SetModeAsync(GlobalOperatingModeDto mode)
    {
        var request = CreateRequest(AgentRequestKind.SetMode) with { Mode = mode };
        await ExecuteRequestAsync(request);
    }

    private async Task SelectDeviceAsync(DeviceViewModel? device)
    {
        if (device is null)
        {
            return;
        }

        try
        {
            var request = CreateRequest(AgentRequestKind.SelectDevice) with { DeviceId = device.Id };
            ApplyResponse(await agentClient.SendAsync(request, lifetimeCancellation.Token));
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or OperationCanceledException or InvalidDataException or JsonException)
        {
            RecentErrorText = "The keyboard selection could not be sent to the Agent.";
        }
    }

    private async Task SendCommandAsync(AgentRequestKind kind)
    {
        await ExecuteRequestAsync(CreateRequest(kind));
    }

    private async Task SaveBindingAsync()
    {
        if (snapshot?.CapturedKey is not { } captured)
        {
            return;
        }

        var binding = new BindingDto(
            Guid.NewGuid(),
            captured.DeviceId,
            new KeyTriggerDto(
                captured.ScanCode,
                captured.VirtualKey,
                captured.IsExtended,
                captured.Transition,
                captured.Modifiers),
            BindingActionKindDto.Notepad,
            IsEnabled: true,
            AllowRepeat: false);
        var request = CreateRequest(AgentRequestKind.SaveNotepadBinding) with { Binding = binding };
        await ExecuteRequestAsync(request);
    }

    private async Task DeleteBindingAsync(object? parameter)
    {
        if (parameter is not BindingViewModel binding)
        {
            return;
        }

        var request = CreateRequest(AgentRequestKind.DeleteBinding) with { BindingId = binding.Id };
        await ExecuteRequestAsync(request);
    }

    private async Task ExecuteRequestAsync(AgentRequest request)
    {
        try
        {
            ApplyResponse(await agentClient.SendAsync(request, lifetimeCancellation.Token));
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or InvalidDataException or JsonException or OperationCanceledException)
        {
            if (!lifetimeCancellation.IsCancellationRequested)
            {
                AgentConnectionText = "Agent unavailable";
                RecentErrorText = "The local Agent request could not be completed.";
            }
        }
    }

    private Task ToggleLanguageAsync()
    {
        isPersian = !isPersian;
        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;
        var current = dictionaries.FirstOrDefault(dictionary =>
            dictionary.Source?.OriginalString.Contains("Strings.", StringComparison.OrdinalIgnoreCase) == true);
        if (current is not null)
        {
            dictionaries.Remove(current);
        }

        dictionaries.Add(new ResourceDictionary
        {
            Source = new Uri(
                isPersian ? "Resources/Strings.fa-IR.xaml" : "Resources/Strings.en-US.xaml",
                UriKind.Relative),
        });
        if (System.Windows.Application.Current.MainWindow is { } window)
        {
            window.FlowDirection = isPersian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }

        LanguageButtonText = isPersian ? "EN" : "FA";
        FooterText = isPersian
            ? "ورودی مجزای غیرانحصاری · بدون Driver · بدون دسترسی Administrator"
            : "Per-device non-exclusive input · no driver · no administrator access";
        return Task.CompletedTask;
    }

    private void ApplyResponse(AgentResponse response)
    {
        if (!response.IsSuccess || response.Snapshot is null)
        {
            RecentErrorText = response.ErrorMessage ?? "The Agent rejected the request.";
            return;
        }

        ApplySnapshot(response.Snapshot);
    }

    private void ApplySnapshot(AgentSnapshotDto next)
    {
        snapshot = next;
        AgentConnectionText = "Agent connected";
        InputStatusText = next.Diagnostics.InputRegistered ? "Registered" : "Not registered";
        CurrentModeText = next.Mode.ToString();

        var previousSelectedId = next.SelectedDeviceId;
        ReplaceDevices(next.Devices);
        selectedDevice = Devices.FirstOrDefault(device => device.Id == previousSelectedId);
        OnPropertyChanged(nameof(SelectedDevice));
        OnPropertyChanged(nameof(SelectedDeviceDetail));

        Bindings.Clear();
        foreach (var binding in next.Bindings)
        {
            Bindings.Add(new BindingViewModel(binding));
        }

        CaptureSummary = next.IsCaptureActive
            ? "Listening… press Numpad 1 on the selected keyboard."
            : next.CapturedKey is { } captured
                ? FormatKey(captured)
                : "No key captured.";
        DiagnosticDeviceText = selectedDevice?.DisplayText ?? "None";
        LastKeyText = next.Diagnostics.LastKeyEvent is { } lastKey ? FormatKey(lastKey) : "None";
        QueueText = $"{next.Diagnostics.QueueLength} pending · {next.Diagnostics.DroppedInputEvents} dropped";
        LastActionText = next.Diagnostics.LastActionResult is { } result
            ? $"{result.Status}: {result.Message}"
            : "None";
        RecentErrorText = next.Diagnostics.RecentError ?? "None";
        startCaptureCommand.RaiseCanExecuteChanged();
        saveBindingCommand.RaiseCanExecuteChanged();
    }

    private void ReplaceDevices(IReadOnlyList<DeviceDto> nextDevices)
    {
        if (Devices.Select(device => device.Id).SequenceEqual(nextDevices.Select(device => device.Id)))
        {
            return;
        }

        Devices.Clear();
        foreach (var device in nextDevices)
        {
            Devices.Add(new DeviceViewModel(device));
        }
    }

    private static string FormatKey(NormalizedKeyEventDto keyEvent) =>
        $"Device {ShortId(keyEvent.DeviceId)} · scan 0x{keyEvent.ScanCode:X2} · " +
        $"VK 0x{keyEvent.VirtualKey:X2} · extended {keyEvent.IsExtended} · {keyEvent.Transition}";

    private static string ShortId(string value) => value.Length <= 12 ? value : value[..12] + "…";

    private static AgentRequest CreateRequest(AgentRequestKind kind) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        kind);
}
