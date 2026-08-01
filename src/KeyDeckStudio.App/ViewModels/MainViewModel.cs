using System.Collections.ObjectModel;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows;
using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.App.Services;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.SmartActions;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Core.Future;
using KeyDeckStudio.Core.KeyboardLayouts;
using Microsoft.Win32;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class MainViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan SnapshotRequestTimeout = TimeSpan.FromMilliseconds(750);
    private readonly IAgentClient agentClient;
    private readonly AgentProcessLauncher agentLauncher;
    private readonly IKeyboardLayoutRepository layoutRepository;
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private readonly AsyncRelayCommand refreshCommand;
    private readonly AsyncRelayCommand saveBindingCommand;
    private readonly AsyncRelayCommand deleteBindingCommand;
    private readonly AsyncRelayCommand startCaptureCommand;
    private readonly AsyncRelayCommand cancelCaptureCommand;
    private readonly AsyncRelayCommand saveVisualBindingCommand;
    private readonly AsyncRelayCommand saveApplicationBindingCommand;
    private readonly AsyncRelayCommand saveAudioBindingCommand;
    private readonly AsyncRelayCommand saveTextBindingCommand;
    private readonly AsyncRelayCommand saveWebsiteBindingCommand;
    private readonly AsyncRelayCommand deleteVisualBindingCommand;
    private readonly RelayCommand selectKeyboardKeyCommand;
    private readonly AsyncRelayCommand renameDeviceCommand;
    private readonly AsyncRelayCommand assignLayoutCommand;
    private readonly RelayCommand identifyDeviceCommand;
    private readonly RelayCommand selectDeviceCardCommand;
    private readonly RelayCommand identifyDeviceCardCommand;
    private readonly RelayCommand generateSmartActionCommand;
    private readonly AsyncRelayCommand applySmartProposalCommand;
    private readonly RelayCommand addSequenceNotepadCommand;
    private readonly RelayCommand addSequenceApplicationCommand;
    private readonly RelayCommand addSequenceAudioCommand;
    private readonly RelayCommand addSequenceTextCommand;
    private readonly RelayCommand addSequenceDelayCommand;
    private readonly RelayCommand removeSequenceStepCommand;
    private readonly RelayCommand clearSequenceCommand;
    private readonly AsyncRelayCommand saveSequenceCommand;
    private readonly AsyncRelayCommand createProfileCommand;
    private readonly AsyncRelayCommand renameProfileCommand;
    private readonly AsyncRelayCommand deleteProfileCommand;
    private readonly AsyncRelayCommand selectProfileCommand;
    private readonly AsyncRelayCommand createLayerCommand;
    private readonly AsyncRelayCommand renameLayerCommand;
    private readonly AsyncRelayCommand deleteLayerCommand;
    private readonly AsyncRelayCommand switchLayerCommand;
    private readonly AsyncRelayCommand toggleGlobalKeyOverrideCommand;
    private AgentSnapshotDto? snapshot;
    private DeviceViewModel? selectedDevice;
    private string agentConnectionText = "Agent connecting…";
    private bool isAgentAvailable;
    private string inputStatusText = "Waiting";
    private string currentModeText = "Unknown";
    private string captureSummary = "No key captured.";
    private string diagnosticDeviceText = "None";
    private string lastKeyText = "None";
    private string queueText = "0 pending";
    private string lastActionText = "None";
    private string recentErrorText = "None";
    private string footerText = "Per-device non-exclusive input · no driver · no administrator access";
    private string deviceIdentificationText = "Press identify, then press one key on the keyboard you want to use.";
    private string languageButtonText = "FA";
    private bool isPersian;
    private KeyboardLayoutOptionViewModel? selectedLayout;
    private KeyboardKeyViewModel? selectedKeyboardKey;
    private KeyTransitionDto selectedVisualTransition = KeyTransitionDto.Down;
    private bool isVisualBindingEnabled = true;
    private double keyboardZoom = 1;
    private double keyboardCanvasWidth = 272;
    private double keyboardCanvasHeight = 340;
    private long lastHandledKeyDownSequence;
    private long identifyAfterKeyDownSequence;
    private DateTimeOffset identifyExpiresAt;
    private bool isIdentifyingDevice;
    private DateTimeOffset? lastHandledCaptureTimestamp;
    private int identifiedKeyCount;
    private string? lastLayoutDeviceId;
    private string? pendingSelectedDeviceId;
    private string? pendingSelectedDeviceName;
    private long deviceSelectionAttempt;
    private DeviceSelectionFeedbackState deviceSelectionFeedbackState;
    private bool selectionFailureNeedsRefresh;
    private string smartActionPrompt = string.Empty;
    private string smartProposalTitle = "No action designed yet";
    private string smartProposalDetail =
        "Describe the result you want. The planner creates a safe action proposal without showing or executing generated code.";
    private string smartProposalStatus = "WAITING FOR REQUEST";
    private SmartActionProposal? smartProposal;
    private string textToInsert = string.Empty;
    private string websiteUrl = string.Empty;
    private string sequenceDelayText = "500";
    private bool showAuxiliaryDevices;
    private bool isLiveInputMonitoringEnabled = true;
    private bool? lastAgentAvailability;
    private bool isModeChangePending;
    private long modeChangeRequestCount;
    private bool isCaptureCommandPending;
    private long captureCommandRequestCount;
    private bool isBindingMutationPending;
    private long bindingMutationRequestCount;
    private bool isDeviceSettingsMutationPending;
    private long deviceSettingsMutationRequestCount;
    private bool isDeviceScanPending;
    private long deviceScanRequestCount;
    private long deviceScanGeneration;
    private long identificationSessionCount;
    private readonly object requestOrderingSync = new();
    private long foregroundRequestGeneration;
    private int foregroundRequestCount;
    private bool isSnapshotPollInFlight;
    private int isDisposed;
    private AutomationProfileViewModel? selectedAutomationProfile;
    private AutomationLayerViewModel? selectedAutomationLayer;
    private string automationProfileName = string.Empty;
    private string automationLayerName = string.Empty;
    private bool isAutomationMutationPending;
    private bool isGlobalKeyOverrideMutationPending;

    internal event Action<bool>? AgentAvailabilityChanged;

    public MainViewModel(
        AgentClient agentClient,
        AgentProcessLauncher agentLauncher,
        IKeyboardLayoutRepository layoutRepository)
        : this(
            (IAgentClient)agentClient,
            agentLauncher,
            layoutRepository,
            automationComposerPreviewEnabled:
                FutureFeatureDefaults.Values[FutureProductFeature.AutomationComposerPreview],
            localAutomationWorkflowEnabled:
                FutureFeatureDefaults.Values[FutureProductFeature.LocalAutomationWorkflow])
    {
    }

    internal MainViewModel(
        IAgentClient agentClient,
        AgentProcessLauncher agentLauncher,
        IKeyboardLayoutRepository layoutRepository,
        bool automationComposerPreviewEnabled = false,
        IAutomationPlanProvider? automationPlanProvider = null,
        bool localAutomationWorkflowEnabled = false)
    {
        this.agentClient = agentClient;
        this.agentLauncher = agentLauncher;
        this.layoutRepository = layoutRepository;
        IsAutomationComposerPreviewEnabled = automationComposerPreviewEnabled;
        IsLocalAutomationWorkflowEnabled =
            automationComposerPreviewEnabled && localAutomationWorkflowEnabled;
        LocalAutomationWorkflowSubmission = new LocalAutomationWorkflowSubmissionCoordinator(
            agentClient,
            automationComposerPreviewEnabled,
            localAutomationWorkflowEnabled,
            TimeProvider.System);
        LocalAutomationWorkflowApproval = new LocalAutomationWorkflowApprovalViewModel(
            LocalAutomationWorkflowSubmission);
        AutomationComposerPreview = new AutomationComposerPreviewViewModel(
            automationPlanProvider ?? new DeterministicAutomationPlanProvider(),
            LocalAutomationWorkflowApproval.SetReviewedProposal);

        EnableCommand = new AsyncRelayCommand(
            _ => SetModeAsync(GlobalOperatingModeDto.Enabled),
            _ => IsAgentAvailable && !isModeChangePending);
        PauseCommand = new AsyncRelayCommand(
            _ => SetModeAsync(GlobalOperatingModeDto.Paused),
            _ => IsAgentAvailable && !isModeChangePending);
        DisableCommand = new AsyncRelayCommand(
            _ => SetModeAsync(GlobalOperatingModeDto.Disabled),
            _ => IsAgentAvailable && !isModeChangePending);
        toggleGlobalKeyOverrideCommand = new AsyncRelayCommand(
            _ => SetGlobalKeyOverrideAsync(),
            _ => IsAgentAvailable && !isGlobalKeyOverrideMutationPending &&
                 snapshot?.GlobalKeyOverrideAvailable == true &&
                 snapshot.Mode == GlobalOperatingModeDto.Enabled);
        ToggleGlobalKeyOverrideCommand = toggleGlobalKeyOverrideCommand;
        refreshCommand = new AsyncRelayCommand(
            _ => RefreshAsync(),
            _ => IsAgentAvailable && !isDeviceScanPending && !isIdentifyingDevice);
        RefreshCommand = refreshCommand;
        startCaptureCommand = new AsyncRelayCommand(
            _ => SetCaptureStateAsync(AgentRequestKind.BeginCapture),
            _ => !isCaptureCommandPending && HasConfirmedSelectedDevice && snapshot?.IsCaptureActive != true);
        StartCaptureCommand = startCaptureCommand;
        cancelCaptureCommand = new AsyncRelayCommand(
            _ => SetCaptureStateAsync(AgentRequestKind.CancelCapture),
            _ => !isCaptureCommandPending && IsAgentAvailable && snapshot?.IsCaptureActive == true);
        CancelCaptureCommand = cancelCaptureCommand;
        saveBindingCommand = new AsyncRelayCommand(
            _ => SaveBindingAsync(),
            _ => !isBindingMutationPending && IsAgentAvailable && snapshot?.CapturedKey is not null);
        SaveBindingCommand = saveBindingCommand;
        deleteBindingCommand = new AsyncRelayCommand(
            DeleteBindingAsync,
            parameter => !isBindingMutationPending && IsAgentAvailable && parameter is BindingViewModel);
        DeleteBindingCommand = deleteBindingCommand;
        ToggleLanguageCommand = new AsyncRelayCommand(_ => ToggleLanguageAsync());
        selectKeyboardKeyCommand = new RelayCommand(
            SelectKeyboardKey,
            parameter => parameter is KeyboardKeyViewModel);
        SelectKeyboardKeyCommand = selectKeyboardKeyCommand;
        saveVisualBindingCommand = new AsyncRelayCommand(
            _ => SaveVisualBindingAsync(),
            _ => !isBindingMutationPending && HasConfirmedSelectedDevice && selectedKeyboardKey is not null);
        SaveVisualBindingCommand = saveVisualBindingCommand;
        saveApplicationBindingCommand = new AsyncRelayCommand(
            _ => ChooseAndSaveApplicationAsync(),
            _ => !isBindingMutationPending && HasConfirmedSelectedDevice && selectedKeyboardKey is not null);
        SaveApplicationBindingCommand = saveApplicationBindingCommand;
        saveAudioBindingCommand = new AsyncRelayCommand(
            _ => ChooseAndSaveAudioAsync(),
            _ => !isBindingMutationPending && HasConfirmedSelectedDevice && selectedKeyboardKey is not null);
        SaveAudioBindingCommand = saveAudioBindingCommand;
        saveTextBindingCommand = new AsyncRelayCommand(
            _ => SaveTextBindingAsync(),
            _ => !isBindingMutationPending && HasConfirmedSelectedDevice && selectedKeyboardKey is not null &&
                 !string.IsNullOrWhiteSpace(TextToInsert) && TextToInsert.Length <= InsertTextAction.MaximumTextLength &&
                 !TextToInsert.Any(char.IsControl));
        SaveTextBindingCommand = saveTextBindingCommand;
        saveWebsiteBindingCommand = new AsyncRelayCommand(
            _ => SaveWebsiteBindingAsync(),
            _parameter => !isBindingMutationPending && HasConfirmedSelectedDevice && selectedKeyboardKey is not null &&
                 ApprovedWebsitePolicy.TryNormalize(WebsiteUrl, out _));
        SaveWebsiteBindingCommand = saveWebsiteBindingCommand;
        deleteVisualBindingCommand = new AsyncRelayCommand(
            _ => DeleteVisualBindingAsync(),
            _ => !isBindingMutationPending && IsAgentAvailable && FindSelectedBinding() is not null);
        DeleteVisualBindingCommand = deleteVisualBindingCommand;
        renameDeviceCommand = new AsyncRelayCommand(
            _ => RenameDeviceAsync(),
            _ => !isDeviceSettingsMutationPending && CanRenameSelectedDevice());
        RenameDeviceCommand = renameDeviceCommand;
        assignLayoutCommand = new AsyncRelayCommand(
            _ => AssignLayoutAsync(),
            _ => !isDeviceSettingsMutationPending && HasConfirmedSelectedDevice && selectedLayout is not null);
        AssignLayoutCommand = assignLayoutCommand;
        identifyDeviceCommand = new RelayCommand(
            _ => BeginDeviceIdentification(),
            _ => IsAgentAvailable && snapshot is not null && !isDeviceScanPending && !isIdentifyingDevice);
        IdentifyDeviceCommand = identifyDeviceCommand;
        selectDeviceCardCommand = new RelayCommand(
            parameter => SelectedDevice = (DeviceViewModel)parameter!,
            parameter => IsAgentAvailable && !isDeviceScanPending && parameter is DeviceViewModel);
        SelectDeviceCardCommand = selectDeviceCardCommand;
        identifyDeviceCardCommand = new RelayCommand(
            IdentifyDeviceCard,
            parameter => IsAgentAvailable && snapshot is not null && !isDeviceScanPending &&
                         !isIdentifyingDevice && parameter is DeviceViewModel);
        IdentifyDeviceCardCommand = identifyDeviceCardCommand;
        generateSmartActionCommand = new RelayCommand(
            _ => GenerateSmartActionProposal(),
            _ => !string.IsNullOrWhiteSpace(SmartActionPrompt));
        GenerateSmartActionCommand = generateSmartActionCommand;
        applySmartProposalCommand = new AsyncRelayCommand(
            _ => ApplySmartProposalAsync(),
            _ => !isBindingMutationPending && smartProposal is not null && HasConfirmedSelectedDevice &&
                 selectedKeyboardKey is not null);
        ApplySmartProposalCommand = applySmartProposalCommand;
        addSequenceNotepadCommand = new RelayCommand(
            _ => AddSequenceStep(new SequenceActionDto(BindingActionKindDto.Notepad)),
            _ => CanAddSequenceStep());
        AddSequenceNotepadCommand = addSequenceNotepadCommand;
        addSequenceApplicationCommand = new RelayCommand(
            _ => ChooseSequenceApplicationStep(),
            _ => CanAddSequenceStep());
        AddSequenceApplicationCommand = addSequenceApplicationCommand;
        addSequenceAudioCommand = new RelayCommand(
            _ => ChooseSequenceAudioStep(),
            _ => CanAddSequenceStep());
        AddSequenceAudioCommand = addSequenceAudioCommand;
        addSequenceTextCommand = new RelayCommand(
            _ => AddSequenceTextStep(),
            _ => CanAddSequenceStep() && !SequenceSteps.Any(step => step.Action.ActionKind == BindingActionKindDto.Text) &&
                 IsTextToInsertValid());
        AddSequenceTextCommand = addSequenceTextCommand;
        addSequenceDelayCommand = new RelayCommand(
            _ => AddSequenceDelayStep(),
            parameter => CanAddSequenceDelay());
        AddSequenceDelayCommand = addSequenceDelayCommand;
        removeSequenceStepCommand = new RelayCommand(
            RemoveSequenceStep,
            parameter => parameter is SequenceStepViewModel);
        RemoveSequenceStepCommand = removeSequenceStepCommand;
        clearSequenceCommand = new RelayCommand(
            _ => ReplaceSequenceSteps([]),
            _ => SequenceSteps.Count > 0);
        ClearSequenceCommand = clearSequenceCommand;
        saveSequenceCommand = new AsyncRelayCommand(
            _ => SaveSequenceBindingAsync(),
            _ => !isBindingMutationPending && HasConfirmedSelectedDevice && selectedKeyboardKey is not null &&
                 SequenceSteps.Count is >= SequenceAction.MinimumActionCount and <= SequenceAction.MaximumActionCount);
        SaveSequenceCommand = saveSequenceCommand;
        createProfileCommand = CreateAutomationCommand(
            AgentRequestKind.CreateAutomationProfile,
            () => IsAutomationNameValid(AutomationProfileName));
        CreateProfileCommand = createProfileCommand;
        renameProfileCommand = CreateAutomationCommand(
            AgentRequestKind.RenameAutomationProfile,
            () => SelectedAutomationProfile is not null && IsAutomationNameValid(AutomationProfileName));
        RenameProfileCommand = renameProfileCommand;
        deleteProfileCommand = CreateAutomationCommand(
            AgentRequestKind.DeleteAutomationProfile,
            () => SelectedAutomationProfile is not null && AutomationProfiles.Count > 1);
        DeleteProfileCommand = deleteProfileCommand;
        selectProfileCommand = CreateAutomationCommand(
            AgentRequestKind.SelectAutomationProfile,
            () => SelectedAutomationProfile is not null && SelectedAutomationProfile.Id != snapshot?.Automation?.SelectedProfileId);
        SelectProfileCommand = selectProfileCommand;
        createLayerCommand = CreateAutomationCommand(
            AgentRequestKind.CreateAutomationLayer,
            () => SelectedAutomationProfile is not null && IsAutomationNameValid(AutomationLayerName));
        CreateLayerCommand = createLayerCommand;
        renameLayerCommand = CreateAutomationCommand(
            AgentRequestKind.RenameAutomationLayer,
            () => SelectedAutomationProfile is not null && SelectedAutomationLayer is not null && IsAutomationNameValid(AutomationLayerName));
        RenameLayerCommand = renameLayerCommand;
        deleteLayerCommand = CreateAutomationCommand(
            AgentRequestKind.DeleteAutomationLayer,
            () => SelectedAutomationProfile is not null && SelectedAutomationLayer is { IsDefault: false } && SelectedAutomationProfile.Layers.Count > 1);
        DeleteLayerCommand = deleteLayerCommand;
        switchLayerCommand = CreateAutomationCommand(
            AgentRequestKind.SwitchAutomationLayer,
            () => SelectedAutomationProfile is not null && SelectedAutomationLayer is { IsEnabled: true, IsActive: false } &&
                  SelectedAutomationProfile.Id == snapshot?.Automation?.SelectedProfileId);
        SwitchLayerCommand = switchLayerCommand;
    }

    public ObservableCollection<DeviceViewModel> Devices { get; } = [];

    public ObservableCollection<BindingViewModel> Bindings { get; } = [];

    public ObservableCollection<KeyboardLayoutOptionViewModel> KeyboardLayouts { get; } = [];

    public ObservableCollection<KeyboardKeyViewModel> KeyboardKeys { get; } = [];

    public ObservableCollection<UnmappedKeyViewModel> UnmappedKeys { get; } = [];

    public ObservableCollection<SequenceStepViewModel> SequenceSteps { get; } = [];

    public ObservableCollection<AutomationProfileViewModel> AutomationProfiles { get; } = [];

    public System.Windows.Input.ICommand CreateProfileCommand { get; }
    public System.Windows.Input.ICommand RenameProfileCommand { get; }
    public System.Windows.Input.ICommand DeleteProfileCommand { get; }
    public System.Windows.Input.ICommand SelectProfileCommand { get; }
    public System.Windows.Input.ICommand CreateLayerCommand { get; }
    public System.Windows.Input.ICommand RenameLayerCommand { get; }
    public System.Windows.Input.ICommand DeleteLayerCommand { get; }
    public System.Windows.Input.ICommand SwitchLayerCommand { get; }

    public AutomationProfileViewModel? SelectedAutomationProfile
    {
        get => selectedAutomationProfile;
        set
        {
            if (SetProperty(ref selectedAutomationProfile, value))
            {
                selectedAutomationLayer = value?.Layers.FirstOrDefault(layer => layer.IsActive) ??
                    (value is { Layers.Count: > 0 } ? value.Layers[0] : null);
                OnPropertyChanged(nameof(SelectedAutomationLayer));
                RaiseAutomationCommandStates();
            }
        }
    }

    public AutomationLayerViewModel? SelectedAutomationLayer
    {
        get => selectedAutomationLayer;
        set
        {
            if (SetProperty(ref selectedAutomationLayer, value))
            {
                RaiseAutomationCommandStates();
            }
        }
    }

    public string AutomationProfileName
    {
        get => automationProfileName;
        set
        {
            if (SetProperty(ref automationProfileName, value))
            {
                RaiseAutomationCommandStates();
            }
        }
    }

    public string AutomationLayerName
    {
        get => automationLayerName;
        set
        {
            if (SetProperty(ref automationLayerName, value))
            {
                RaiseAutomationCommandStates();
            }
        }
    }

    internal bool HasConfirmedSelectedDevice => IsAgentAvailable && !selectionFailureNeedsRefresh && selectedDevice is not null &&
        string.Equals(snapshot?.SelectedDeviceId, selectedDevice.Id, StringComparison.Ordinal);

    internal bool IsDeviceSelectionPending =>
        deviceSelectionFeedbackState == DeviceSelectionFeedbackState.Pending;

    internal long DeviceSelectionAttemptCount => Volatile.Read(ref deviceSelectionAttempt);

    internal bool IsModeChangePending => isModeChangePending;

    internal long ModeChangeRequestCount => Volatile.Read(ref modeChangeRequestCount);

    internal bool IsCaptureCommandPending => isCaptureCommandPending;

    internal long CaptureCommandRequestCount => Volatile.Read(ref captureCommandRequestCount);

    internal bool IsCaptureActive => snapshot?.IsCaptureActive == true;

    internal bool IsBindingMutationPending => isBindingMutationPending;

    internal long BindingMutationRequestCount => Volatile.Read(ref bindingMutationRequestCount);

    internal bool IsDeviceSettingsMutationPending => isDeviceSettingsMutationPending;

    internal long DeviceSettingsMutationRequestCount => Volatile.Read(ref deviceSettingsMutationRequestCount);

    internal bool IsDeviceScanPending => isDeviceScanPending;

    internal long DeviceScanRequestCount => Volatile.Read(ref deviceScanRequestCount);

    internal bool IsIdentifyingDevice => isIdentifyingDevice;

    internal long IdentificationSessionCount => Volatile.Read(ref identificationSessionCount);

    internal bool IsForegroundRequestPending
    {
        get
        {
            lock (requestOrderingSync)
            {
                return foregroundRequestCount > 0;
            }
        }
    }

    internal bool IsSnapshotPollInFlight
    {
        get
        {
            lock (requestOrderingSync)
            {
                return isSnapshotPollInFlight;
            }
        }
    }

    public IReadOnlyList<KeyTransitionDto> VisualTransitions { get; } =
        [KeyTransitionDto.Down, KeyTransitionDto.Up];

    public System.Windows.Input.ICommand EnableCommand { get; }

    public System.Windows.Input.ICommand PauseCommand { get; }

    public System.Windows.Input.ICommand DisableCommand { get; }

    public System.Windows.Input.ICommand ToggleGlobalKeyOverrideCommand { get; }

    public bool IsGlobalKeyOverrideEnabled => snapshot?.GlobalKeyOverrideEnabled == true;

    public string GlobalKeyOverrideButtonText => IsGlobalKeyOverrideEnabled
        ? L("TURN OFF KEY OVERRIDE", "خاموش‌کردن تغییر کامل کلید")
        : L("TURN ON KEY OVERRIDE", "روشن‌کردن تغییر کامل کلید");

    public string GlobalKeyOverrideStatusText => snapshot?.GlobalKeyOverrideAvailable != true
        ? L(
            "Unavailable · keys keep their normal Windows behavior",
            "در دسترس نیست · رفتار عادی کلیدها در ویندوز باقی می‌ماند")
        : IsGlobalKeyOverrideEnabled
            ? L(
                "ON · assigned keys are blocked globally on every keyboard",
                "روشن · کلیدهای دارای عملیات روی همهٔ کیبوردها مسدود می‌شوند")
            : L(
                "OFF · optional and session-only; affects the same key on every keyboard",
                "خاموش · اختیاری و فقط برای این اجرا؛ همان کلید را روی همهٔ کیبوردها تغییر می‌دهد");

    public System.Windows.Input.ICommand RefreshCommand { get; }

    public System.Windows.Input.ICommand StartCaptureCommand { get; }

    public System.Windows.Input.ICommand CancelCaptureCommand { get; }

    public System.Windows.Input.ICommand SaveBindingCommand { get; }

    public System.Windows.Input.ICommand DeleteBindingCommand { get; }

    public System.Windows.Input.ICommand ToggleLanguageCommand { get; }

    public System.Windows.Input.ICommand SelectKeyboardKeyCommand { get; }

    public System.Windows.Input.ICommand SaveVisualBindingCommand { get; }

    public System.Windows.Input.ICommand SaveApplicationBindingCommand { get; }

    public System.Windows.Input.ICommand SaveAudioBindingCommand { get; }

    public System.Windows.Input.ICommand SaveTextBindingCommand { get; }

    public System.Windows.Input.ICommand SaveWebsiteBindingCommand { get; }

    public System.Windows.Input.ICommand DeleteVisualBindingCommand { get; }

    public System.Windows.Input.ICommand RenameDeviceCommand { get; }

    public System.Windows.Input.ICommand AssignLayoutCommand { get; }

    public System.Windows.Input.ICommand IdentifyDeviceCommand { get; }

    public System.Windows.Input.ICommand SelectDeviceCardCommand { get; }

    public System.Windows.Input.ICommand IdentifyDeviceCardCommand { get; }

    public System.Windows.Input.ICommand GenerateSmartActionCommand { get; }

    public System.Windows.Input.ICommand ApplySmartProposalCommand { get; }

    public bool IsAutomationComposerPreviewEnabled { get; }

    public bool IsLocalAutomationWorkflowEnabled { get; }

    public AutomationComposerPreviewViewModel AutomationComposerPreview { get; }

    internal LocalAutomationWorkflowSubmissionCoordinator LocalAutomationWorkflowSubmission { get; }

    public LocalAutomationWorkflowApprovalViewModel LocalAutomationWorkflowApproval { get; }

    public System.Windows.Input.ICommand AddSequenceNotepadCommand { get; }

    public System.Windows.Input.ICommand AddSequenceApplicationCommand { get; }

    public System.Windows.Input.ICommand AddSequenceAudioCommand { get; }

    public System.Windows.Input.ICommand AddSequenceTextCommand { get; }

    public System.Windows.Input.ICommand AddSequenceDelayCommand { get; }

    public System.Windows.Input.ICommand RemoveSequenceStepCommand { get; }

    public System.Windows.Input.ICommand ClearSequenceCommand { get; }

    public System.Windows.Input.ICommand SaveSequenceCommand { get; }

    public DeviceViewModel? SelectedDevice
    {
        get => selectedDevice;
        set
        {
            if (!IsAgentAvailable || isDeviceScanPending)
            {
                OnPropertyChanged(nameof(SelectedDevice));
                return;
            }

            if (SetProperty(ref selectedDevice, value))
            {
                lastLayoutDeviceId = null;
                var attempt = Interlocked.Increment(ref deviceSelectionAttempt);
                pendingSelectedDeviceId = value?.Id;
                pendingSelectedDeviceName = value?.DisplayText;
                selectionFailureNeedsRefresh = false;
                deviceSelectionFeedbackState = value is null
                    ? DeviceSelectionFeedbackState.Idle
                    : DeviceSelectionFeedbackState.Pending;
                OnPropertyChanged(nameof(SelectedDeviceDetail));
                OnPropertyChanged(nameof(DeviceSelectionStatusText));
                RaiseDeviceDependentCommandStates();
                _ = SelectDeviceAsync(value, attempt);
            }
        }
    }

    public string SelectedDeviceDetail => selectedDevice?.Detail ??
        L("Select one physical keyboard.", "یک کیبورد فیزیکی را انتخاب کنید.");

    public string DeviceSelectionStatusText => deviceSelectionFeedbackState switch
    {
        DeviceSelectionFeedbackState.Pending => L(
            $"Waiting for Agent confirmation: {pendingSelectedDeviceName}",
            $"در انتظار تأیید Agent: {Technical(pendingSelectedDeviceName ?? string.Empty)}"),
        DeviceSelectionFeedbackState.Confirmed when selectedDevice is not null => L(
            $"Agent confirmed: {selectedDevice.DisplayText}",
            $"Agent تأیید کرد: {Technical(selectedDevice.DisplayText)}"),
        DeviceSelectionFeedbackState.Failed => L(
            "Device selection failed. The last confirmed selection remains active.",
            "انتخاب دستگاه ناموفق بود؛ آخرین انتخاب تأییدشده فعال می‌ماند."),
        DeviceSelectionFeedbackState.Unavailable => L(
            "Agent unavailable. Selection will be restored after reconnect.",
            "Agent در دسترس نیست؛ انتخاب دستگاه پس از اتصال دوباره بازیابی می‌شود."),
        _ => L(
            "Select a physical keyboard to continue.",
            "برای ادامه یک کیبورد فیزیکی انتخاب کنید."),
    };

    public bool ShowAuxiliaryDevices
    {
        get => showAuxiliaryDevices;
        set
        {
            if (SetProperty(ref showAuxiliaryDevices, value) && snapshot is not null)
            {
                RefreshVisibleDevices(snapshot);
            }
        }
    }

    public bool IsLiveInputMonitoringEnabled
    {
        get => isLiveInputMonitoringEnabled;
        set
        {
            if (!SetProperty(ref isLiveInputMonitoringEnabled, value))
            {
                return;
            }

            if (!value)
            {
                foreach (var key in KeyboardKeys)
                {
                    key.IsPressed = false;
                }
            }
            else if (snapshot is not null)
            {
                ApplyKeyboardSnapshot(snapshot);
            }

            OnPropertyChanged(nameof(DesignerStatusText));
        }
    }

    public string DeviceIdentificationText
    {
        get => deviceIdentificationText;
        private set => SetProperty(ref deviceIdentificationText, value);
    }

    public string AgentConnectionText { get => agentConnectionText; private set => SetProperty(ref agentConnectionText, value); }

    public bool IsAgentAvailable { get => isAgentAvailable; private set => SetProperty(ref isAgentAvailable, value); }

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

    public KeyboardLayoutOptionViewModel? SelectedLayout
    {
        get => selectedLayout;
        set
        {
            if (SetProperty(ref selectedLayout, value) && value is not null)
            {
                ApplyLayout(value.Definition);
                if (snapshot is not null)
                {
                    ApplyKeyboardSnapshot(snapshot);
                }
            }
        }
    }

    public KeyboardKeyViewModel? SelectedKeyboardKey
    {
        get => selectedKeyboardKey;
        private set
        {
            if (selectedKeyboardKey is not null)
            {
                selectedKeyboardKey.IsSelected = false;
            }

            if (SetProperty(ref selectedKeyboardKey, value))
            {
                if (value is not null)
                {
                    value.IsSelected = true;
                }

                OnPropertyChanged(nameof(SelectedKeyTitle));
                OnPropertyChanged(nameof(SelectedKeyIdentity));
                OnPropertyChanged(nameof(SelectedKeyBindingText));
                OnPropertyChanged(nameof(SelectedKeyActionText));
                OnPropertyChanged(nameof(SmartSelectedKeyText));
                OnPropertyChanged(nameof(QuickSetupReadinessText));
                UpdateComposerSelection();
                saveVisualBindingCommand.RaiseCanExecuteChanged();
                saveApplicationBindingCommand.RaiseCanExecuteChanged();
                saveAudioBindingCommand.RaiseCanExecuteChanged();
                saveTextBindingCommand.RaiseCanExecuteChanged();
                saveWebsiteBindingCommand.RaiseCanExecuteChanged();
                deleteVisualBindingCommand.RaiseCanExecuteChanged();
                applySmartProposalCommand.RaiseCanExecuteChanged();
                ReplaceSequenceSteps([]);
            }
        }
    }

    public string SelectedKeyTitle => SelectedKeyboardKey?.Label ??
        (isPersian ? "یک کلید را انتخاب کنید" : "Select a key");

    public string SelectedKeyIdentity => SelectedKeyboardKey?.PhysicalIdentity ??
        (isPersian ? "روی یک کلید کلیک کنید یا دریافت را شروع کنید." : "Click a keycap or start capture.");

    public string SelectedKeyBindingText => FindSelectedBinding() is { } binding
        ? isPersian
            ? $"اختصاص‌یافته به {FormatBindingAction(binding)}"
            : $"Assigned to {FormatBindingAction(binding)}"
        : isPersian ? "بدون اتصال" : "Unassigned";

    public string SelectedKeyActionText => FindSelectedBinding() is { } binding
        ? FormatBindingAction(binding)
        : isPersian ? "یک عملیات را از پایین انتخاب کنید" : "Choose an action below";

    public string TextToInsert
    {
        get => textToInsert;
        set
        {
            if (SetProperty(ref textToInsert, value))
            {
                saveTextBindingCommand.RaiseCanExecuteChanged();
                addSequenceTextCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(SequenceStatusText));
            }
        }
    }

    public string WebsiteUrl
    {
        get => websiteUrl;
        set
        {
            if (SetProperty(ref websiteUrl, value))
            {
                saveWebsiteBindingCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SequenceDelayText
    {
        get => sequenceDelayText;
        set
        {
            if (SetProperty(ref sequenceDelayText, value))
            {
                addSequenceDelayCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(SequenceStatusText));
            }
        }
    }

    public string SequenceStatusText
    {
        get
        {
            if (TextToInsert.Length > 0 && !IsTextToInsertValid())
            {
                return L(
                    "Typed text must contain 1–500 visible characters and no control characters.",
                    "متن باید بین ۱ تا ۵۰۰ نویسهٔ قابل‌نمایش و بدون نویسهٔ کنترلی باشد.");
            }

            if (!TryGetSequenceDelay(out _))
            {
                return L(
                    "Delay must be a whole number from 50 to 10000 milliseconds.",
                    "تأخیر باید عددی صحیح بین ۵۰ تا ۱۰۰۰۰ میلی‌ثانیه باشد.");
            }

            return SequenceSteps.Count switch
            {
                0 => L(
                    "Add 2–8 actions. They run from top to bottom.",
                    "بین ۲ تا ۸ عملیات اضافه کنید؛ به‌ترتیب اجرا می‌شوند."),
                1 => L(
                    "Add at least one more action before saving.",
                    "پیش از ذخیره، حداقل یک عملیات دیگر اضافه کنید."),
                _ => L(
                    $"{SequenceSteps.Count} actions ready · stops on the first failure",
                    $"{SequenceSteps.Count} عملیات آماده است · با اولین خطا متوقف می‌شود"),
            };
        }
    }

    public KeyTransitionDto SelectedVisualTransition
    {
        get => selectedVisualTransition;
        set
        {
            if (SetProperty(ref selectedVisualTransition, value))
            {
                RefreshSelectedEditor();
            }
        }
    }

    public bool IsVisualBindingEnabled
    {
        get => isVisualBindingEnabled;
        set => SetProperty(ref isVisualBindingEnabled, value);
    }

    public double KeyboardZoom
    {
        get => keyboardZoom;
        set => SetProperty(ref keyboardZoom, Math.Clamp(value, 0.55, 1.8));
    }

    public double KeyboardCanvasWidth { get => keyboardCanvasWidth; private set => SetProperty(ref keyboardCanvasWidth, value); }

    public double KeyboardCanvasHeight { get => keyboardCanvasHeight; private set => SetProperty(ref keyboardCanvasHeight, value); }

    public string CaptureCountdownText => !IsAgentAvailable
        ? L("Capture unavailable until the Agent reconnects.", "دریافت تا اتصال دوبارهٔ Agent در دسترس نیست.")
        : snapshot?.IsCaptureActive == true && snapshot.CaptureExpiresAt is { } deadline
        ? isPersian
            ? $"در حال دریافت · {Math.Max(0, Math.Ceiling((deadline - DateTimeOffset.UtcNow).TotalSeconds))} ثانیه · Esc لغو می‌کند"
            : $"Listening · {Math.Max(0, Math.Ceiling((deadline - DateTimeOffset.UtcNow).TotalSeconds))}s · Esc cancels"
        : isPersian ? "دریافت غیرفعال است" : "Capture is idle";

    public string DesignerStatusText => isPersian
        ? $"نمایش زنده {(IsLiveInputMonitoringEnabled ? "روشن" : "خاموش")} · " +
          $"{KeyboardKeys.Count} کلید · {KeyboardKeys.Count(key => key.IsAssigned)} اختصاص‌یافته · " +
          $"{identifiedKeyCount} شناسایی‌شده · {UnmappedKeys.Count} بدون نگاشت"
        : $"Live input {(IsLiveInputMonitoringEnabled ? "on" : "off")} · " +
          $"{KeyboardKeys.Count} keys · {KeyboardKeys.Count(key => key.IsAssigned)} assigned · " +
          $"{identifiedKeyCount} identified · {UnmappedKeys.Count} unmapped";

    public string SmartActionPrompt
    {
        get => smartActionPrompt;
        set
        {
            if (SetProperty(ref smartActionPrompt, value))
            {
                smartProposal = null;
                SmartProposalStatus = string.IsNullOrWhiteSpace(value)
                    ? L("WAITING FOR REQUEST", "در انتظار درخواست")
                    : L("REQUEST CHANGED · DESIGN AGAIN", "درخواست تغییر کرد · دوباره طراحی کنید");
                generateSmartActionCommand.RaiseCanExecuteChanged();
                applySmartProposalCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SmartProposalTitle
    {
        get => smartProposalTitle;
        private set => SetProperty(ref smartProposalTitle, value);
    }

    public string SmartProposalDetail
    {
        get => smartProposalDetail;
        private set => SetProperty(ref smartProposalDetail, value);
    }

    public string SmartProposalStatus
    {
        get => smartProposalStatus;
        private set => SetProperty(ref smartProposalStatus, value);
    }

    public string SmartSelectedKeyText => SelectedKeyboardKey is null
        ? L("NO KEY SELECTED · choose a key in Key Mapper first", "کلیدی انتخاب نشده · ابتدا یک کلید را در طراح انتخاب کنید")
        : L(
            $"TARGET · {SelectedKeyboardKey.Label} · {SelectedKeyboardKey.PhysicalIdentity}",
            $"کلید مقصد · {SelectedKeyboardKey.Label} · {SelectedKeyboardKey.PhysicalIdentity}");

    public string QuickSetupReadinessText => !IsAgentAvailable
        ? L("Agent unavailable · reconnecting", "عامل در دسترس نیست · تلاش برای اتصال دوباره")
        : IsDeviceSelectionPending
            ? L("Confirming the selected keyboard…", "در حال تأیید صفحه‌کلید انتخاب‌شده…")
            : Devices.Count == 0
                ? L("No physical keyboard found · refresh devices", "صفحه‌کلید فیزیکی پیدا نشد · دستگاه‌ها را بازخوانی کنید")
                : !HasConfirmedSelectedDevice
                    ? L("Choose a physical keyboard", "یک صفحه‌کلید فیزیکی انتخاب کنید")
                    : snapshot?.IsCaptureActive == true
                        ? L("Listening · press the target key", "در حال شنود · کلید مقصد را فشار دهید")
                        : SelectedKeyboardKey is not null
                            ? L($"Target selected · {SelectedKeyboardKey.Label}", $"کلید مقصد انتخاب شد · {SelectedKeyboardKey.Label}")
                            : L("Keyboard confirmed · ready to listen", "صفحه‌کلید تأیید شد · آماده‌ی شنود");

    public async Task InitializeAsync(bool allowAgentLaunch = true)
    {
        try
        {
            await LoadLayoutsAsync();
            if (!await TryRefreshAsync())
            {
                if (allowAgentLaunch)
                {
                    _ = agentLauncher.TryStartBuiltAgent(out var launchError);
                    if (launchError is not null)
                    {
                        RecentErrorText = launchError;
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
            AutomationComposerPreview.Dispose();
            LocalAutomationWorkflowApproval.Dispose();
            LocalAutomationWorkflowSubmission.Dispose();
        }
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var delay = selectedDevice is not null || snapshot?.IsCaptureActive == true || isIdentifyingDevice
                    ? TimeSpan.FromMilliseconds(90)
                    : TimeSpan.FromMilliseconds(750);
                await Task.Delay(delay, cancellationToken);
                if (!isDeviceScanPending)
                {
                    _ = await TryRefreshAsync();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal App shutdown.
        }
    }

    private async Task RefreshAsync()
    {
        if (isDeviceScanPending || isIdentifyingDevice || !IsAgentAvailable)
        {
            return;
        }

        isDeviceScanPending = true;
        Interlocked.Increment(ref deviceScanRequestCount);
        Interlocked.Increment(ref deviceScanGeneration);
        RaiseDeviceScanCommandStates();
        try
        {
            await ExecuteRequestAsync(CreateRequest(AgentRequestKind.ScanDevices));
        }
        finally
        {
            isDeviceScanPending = false;
            RaiseDeviceScanCommandStates();
        }
    }

    internal async Task<bool> TryRefreshAsync()
    {
        if (!TryBeginSnapshotPoll(out var foregroundGeneration))
        {
            return IsAgentAvailable;
        }

        var scanGeneration = Volatile.Read(ref deviceScanGeneration);
        try
        {
            var response = await agentClient.SendAsync(
                CreateRequest(AgentRequestKind.GetSnapshot),
                lifetimeCancellation.Token,
                SnapshotRequestTimeout);
            TryApplySnapshotPoll(response, foregroundGeneration, scanGeneration);
            return response.IsSuccess;
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or OperationCanceledException or
                ObjectDisposedException or InvalidDataException or JsonException)
        {
            if (!lifetimeCancellation.IsCancellationRequested)
            {
                TryApplySnapshotPollFailure(foregroundGeneration);
            }

            return false;
        }
        finally
        {
            EndSnapshotPoll();
        }
    }

    private bool TryBeginSnapshotPoll(out long foregroundGeneration)
    {
        lock (requestOrderingSync)
        {
            foregroundGeneration = foregroundRequestGeneration;
            if (foregroundRequestCount > 0 || isSnapshotPollInFlight)
            {
                return false;
            }

            isSnapshotPollInFlight = true;
            return true;
        }
    }

    private void TryApplySnapshotPoll(
        AgentResponse response,
        long foregroundGeneration,
        long scanGeneration)
    {
        lock (requestOrderingSync)
        {
            if (foregroundRequestCount != 0 ||
                foregroundRequestGeneration != foregroundGeneration ||
                isDeviceScanPending ||
                scanGeneration != Volatile.Read(ref deviceScanGeneration) ||
                lifetimeCancellation.IsCancellationRequested)
            {
                return;
            }

            ApplyResponse(response);
        }
    }

    private void TryApplySnapshotPollFailure(long foregroundGeneration)
    {
        lock (requestOrderingSync)
        {
            if (foregroundRequestCount != 0 ||
                foregroundRequestGeneration != foregroundGeneration ||
                lifetimeCancellation.IsCancellationRequested)
            {
                return;
            }

            RecentErrorText = L("Cannot reach the local Agent.", "ارتباط با Agent محلی برقرار نشد.");
            SetAgentAvailability(isAvailable: false);
        }
    }

    private void EndSnapshotPoll()
    {
        lock (requestOrderingSync)
        {
            isSnapshotPollInFlight = false;
        }
    }

    private void BeginForegroundRequest()
    {
        lock (requestOrderingSync)
        {
            foregroundRequestGeneration++;
            foregroundRequestCount++;
        }
    }

    private void EndForegroundRequest()
    {
        lock (requestOrderingSync)
        {
            if (foregroundRequestCount <= 0)
            {
                throw new InvalidOperationException("Foreground Agent request ownership is unbalanced.");
            }

            foregroundRequestCount--;
        }
    }

    private async Task SetModeAsync(GlobalOperatingModeDto mode)
    {
        if (isModeChangePending || !IsAgentAvailable)
        {
            return;
        }

        isModeChangePending = true;
        Interlocked.Increment(ref modeChangeRequestCount);
        RaiseDeviceDependentCommandStates();
        RaiseAutomationCommandStates();
        try
        {
            var request = CreateRequest(AgentRequestKind.SetMode) with { Mode = mode };
            await ExecuteRequestAsync(request);
        }
        finally
        {
            isModeChangePending = false;
            RaiseDeviceDependentCommandStates();
        }
    }

    private async Task SetCaptureStateAsync(AgentRequestKind kind)
    {
        if (isCaptureCommandPending || !IsAgentAvailable ||
            kind is not (AgentRequestKind.BeginCapture or AgentRequestKind.CancelCapture))
        {
            return;
        }

        isCaptureCommandPending = true;
        Interlocked.Increment(ref captureCommandRequestCount);
        startCaptureCommand.RaiseCanExecuteChanged();
        cancelCaptureCommand.RaiseCanExecuteChanged();
        try
        {
            await ExecuteRequestAsync(CreateRequest(kind));
        }
        finally
        {
            isCaptureCommandPending = false;
            startCaptureCommand.RaiseCanExecuteChanged();
            cancelCaptureCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task SelectDeviceAsync(DeviceViewModel? device, long attempt)
    {
        if (device is null)
        {
            return;
        }

        BeginForegroundRequest();
        try
        {
            var request = CreateRequest(AgentRequestKind.SelectDevice) with { DeviceId = device.Id };
            var response = await agentClient.SendAsync(request, lifetimeCancellation.Token);
            if (lifetimeCancellation.IsCancellationRequested)
            {
                return;
            }

            if (attempt != Volatile.Read(ref deviceSelectionAttempt))
            {
                return;
            }

            if (!response.IsSuccess || response.Snapshot is null)
            {
                CompleteDeviceSelectionFailure(
                    attempt,
                    response.ErrorMessage ?? L(
                        "The Agent rejected the keyboard selection.",
                        "Agent انتخاب کیبورد را نپذیرفت."));
                return;
            }

            ApplySnapshot(response.Snapshot);
            if (!string.Equals(response.Snapshot.SelectedDeviceId, device.Id, StringComparison.Ordinal))
            {
                CompleteDeviceSelectionFailure(
                    attempt,
                    L(
                        "The Agent did not confirm the requested keyboard.",
                        "Agent کیبورد درخواستی را تأیید نکرد."));
            }
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or OperationCanceledException or
                ObjectDisposedException or InvalidDataException or JsonException)
        {
            if (!lifetimeCancellation.IsCancellationRequested)
            {
                RecentErrorText = L(
                    "The keyboard selection could not be sent to the Agent.",
                    "انتخاب کیبورد برای Agent ارسال نشد.");
                SetAgentAvailability(isAvailable: false);
            }
        }
        finally
        {
            EndForegroundRequest();
        }
    }

    private void CompleteDeviceSelectionFailure(long attempt, string errorMessage)
    {
        if (attempt != Volatile.Read(ref deviceSelectionAttempt))
        {
            return;
        }

        pendingSelectedDeviceId = null;
        pendingSelectedDeviceName = null;
        selectionFailureNeedsRefresh = true;
        deviceSelectionFeedbackState = DeviceSelectionFeedbackState.Failed;
        selectedDevice = Devices.FirstOrDefault(device =>
            string.Equals(device.Id, snapshot?.SelectedDeviceId, StringComparison.Ordinal));
        RecentErrorText = errorMessage;
        OnPropertyChanged(nameof(SelectedDevice));
        OnPropertyChanged(nameof(SelectedDeviceDetail));
        OnPropertyChanged(nameof(DeviceSelectionStatusText));
        RaiseDeviceDependentCommandStates();
    }

    private async Task SendCommandAsync(AgentRequestKind kind)
    {
        await ExecuteRequestAsync(CreateRequest(kind));
    }

    private async Task SetGlobalKeyOverrideAsync()
    {
        if (isGlobalKeyOverrideMutationPending || snapshot?.GlobalKeyOverrideAvailable != true)
        {
            return;
        }

        isGlobalKeyOverrideMutationPending = true;
        toggleGlobalKeyOverrideCommand.RaiseCanExecuteChanged();
        try
        {
            await ExecuteRequestAsync(CreateRequest(AgentRequestKind.SetGlobalKeyOverride) with
            {
                GlobalKeyOverrideEnabled = !IsGlobalKeyOverrideEnabled,
            });
        }
        finally
        {
            isGlobalKeyOverrideMutationPending = false;
            toggleGlobalKeyOverrideCommand.RaiseCanExecuteChanged();
        }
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
        await ExecuteBindingMutationAsync(request);
    }

    private async Task DeleteBindingAsync(object? parameter)
    {
        if (parameter is not BindingViewModel binding)
        {
            return;
        }

        var request = CreateRequest(AgentRequestKind.DeleteBinding) with { BindingId = binding.Id };
        await ExecuteBindingMutationAsync(request);
    }

    private async Task<bool> ExecuteBindingMutationAsync(AgentRequest request)
    {
        if (isBindingMutationPending || !IsAgentAvailable)
        {
            return false;
        }

        isBindingMutationPending = true;
        Interlocked.Increment(ref bindingMutationRequestCount);
        RaiseBindingMutationCommandStates();
        try
        {
            return await ExecuteRequestAsync(request);
        }
        finally
        {
            isBindingMutationPending = false;
            RaiseBindingMutationCommandStates();
        }
    }

    private async Task<bool> ExecuteRequestAsync(AgentRequest request)
    {
        BeginForegroundRequest();
        try
        {
            var response = await agentClient.SendAsync(request, lifetimeCancellation.Token);
            if (lifetimeCancellation.IsCancellationRequested)
            {
                return false;
            }

            ApplyResponse(response);
            return response.IsSuccess;
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or InvalidDataException or JsonException or
                OperationCanceledException or ObjectDisposedException)
        {
            if (!lifetimeCancellation.IsCancellationRequested)
            {
                RecentErrorText = L(
                    "The local Agent request could not be completed.",
                    "درخواست Agent محلی کامل نشد.");
                SetAgentAvailability(isAvailable: false);
            }

            return false;
        }
        finally
        {
            EndForegroundRequest();
        }
    }

    private AsyncRelayCommand CreateAutomationCommand(AgentRequestKind kind, Func<bool> canExecute) =>
        new(_ => ExecuteAutomationMutationAsync(kind), _ => IsAgentAvailable && !isAutomationMutationPending && canExecute());

    private async Task ExecuteAutomationMutationAsync(AgentRequestKind kind)
    {
        if (isAutomationMutationPending)
        {
            return;
        }

        var profile = SelectedAutomationProfile;
        var layer = SelectedAutomationLayer;
        var request = CreateRequest(kind) with
        {
            ProfileId = kind == AgentRequestKind.CreateAutomationProfile ? null : profile?.Id,
            LayerId = kind is AgentRequestKind.RenameAutomationLayer or AgentRequestKind.DeleteAutomationLayer or AgentRequestKind.SwitchAutomationLayer
                ? layer?.Id
                : null,
            ExpectedRevision = kind == AgentRequestKind.CreateAutomationProfile ? null : profile?.Revision,
            Name = kind is AgentRequestKind.CreateAutomationProfile or AgentRequestKind.RenameAutomationProfile
                ? AutomationProfileName.Trim()
                : kind is AgentRequestKind.CreateAutomationLayer or AgentRequestKind.RenameAutomationLayer
                    ? AutomationLayerName.Trim()
                    : null,
        };

        isAutomationMutationPending = true;
        RaiseAutomationCommandStates();
        try
        {
            if (await ExecuteRequestAsync(request))
            {
                if (kind == AgentRequestKind.CreateAutomationProfile && snapshot?.Automation is { } automation)
                {
                    SelectedAutomationProfile = AutomationProfiles.FirstOrDefault(
                        profileCandidate => profileCandidate.Id == automation.SelectedProfileId);
                }

                AutomationProfileName = string.Empty;
                AutomationLayerName = string.Empty;
            }
        }
        finally
        {
            isAutomationMutationPending = false;
            RaiseAutomationCommandStates();
        }
    }

    private static bool IsAutomationNameValid(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 64 && !value.Any(char.IsControl);

    private void RaiseAutomationCommandStates()
    {
        createProfileCommand?.RaiseCanExecuteChanged();
        renameProfileCommand?.RaiseCanExecuteChanged();
        deleteProfileCommand?.RaiseCanExecuteChanged();
        selectProfileCommand?.RaiseCanExecuteChanged();
        createLayerCommand?.RaiseCanExecuteChanged();
        renameLayerCommand?.RaiseCanExecuteChanged();
        deleteLayerCommand?.RaiseCanExecuteChanged();
        switchLayerCommand?.RaiseCanExecuteChanged();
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
        if (snapshot is not null)
        {
            ApplySnapshot(snapshot, confirmsAgentAvailability: false);
        }
        else
        {
            AgentConnectionText = L("Agent connecting…", "در حال اتصال به Agent…");
            InputStatusText = L("Waiting", "در انتظار");
            CurrentModeText = L("Unknown", "نامشخص");
            CaptureSummary = L("No key captured.", "هنوز کلیدی دریافت نشده است.");
            DiagnosticDeviceText = L("None", "هیچ‌کدام");
            LastKeyText = L("None", "هیچ‌کدام");
            LastActionText = L("None", "هیچ‌کدام");
            RecentErrorText = L("None", "هیچ‌کدام");
        }

        DeviceIdentificationText = isIdentifyingDevice
            ? L(
                "Listening for any keyboard · press one key within 15 seconds.",
                "در حال شناسایی کیبورد · تا ۱۵ ثانیه یک کلید را فشار دهید.")
            : L(
                "Press identify, then press one key on the keyboard you want to use.",
                "شناسایی را بزنید، سپس روی کیبورد موردنظر یک کلید فشار دهید.");
        ReplaceSequenceSteps(SequenceSteps.Select(step => step.Action).ToArray());
        if (string.IsNullOrWhiteSpace(SmartActionPrompt))
        {
            SmartProposalTitle = L("No action designed yet", "هنوز عملیاتی طراحی نشده است");
            SmartProposalDetail = L(
                "Describe the result you want. The planner creates a safe action proposal without showing or executing generated code.",
                "نتیجهٔ موردنظر را توضیح دهید؛ طراح بدون نمایش یا اجرای کد تولیدشده، یک پیشنهاد امن می‌سازد.");
            SmartProposalStatus = L("WAITING FOR REQUEST", "در انتظار درخواست");
        }
        OnPropertyChanged(nameof(SelectedKeyTitle));
        OnPropertyChanged(nameof(SelectedKeyIdentity));
        OnPropertyChanged(nameof(SelectedKeyBindingText));
        OnPropertyChanged(nameof(SelectedKeyActionText));
        OnPropertyChanged(nameof(SequenceStatusText));
        OnPropertyChanged(nameof(CaptureCountdownText));
        OnPropertyChanged(nameof(DesignerStatusText));
        OnPropertyChanged(nameof(DeviceSelectionStatusText));
        OnPropertyChanged(nameof(SmartSelectedKeyText));
        OnPropertyChanged(nameof(QuickSetupReadinessText));
        return Task.CompletedTask;
    }

    private void ApplyResponse(AgentResponse response)
    {
        if (!response.IsSuccess || response.Snapshot is null)
        {
            RecentErrorText = response.ErrorMessage ??
                L("The Agent rejected the request.", "Agent درخواست را نپذیرفت.");
            return;
        }

        ApplySnapshot(response.Snapshot);
    }

    private void ApplySnapshot(AgentSnapshotDto next, bool confirmsAgentAvailability = true)
    {
        snapshot = next;
        OnPropertyChanged(nameof(IsGlobalKeyOverrideEnabled));
        OnPropertyChanged(nameof(GlobalKeyOverrideButtonText));
        OnPropertyChanged(nameof(GlobalKeyOverrideStatusText));
        toggleGlobalKeyOverrideCommand.RaiseCanExecuteChanged();
        ApplyAutomationSnapshot(next.Automation);
        InputStatusText = next.Diagnostics.InputRegistered
            ? L("Registered", "ثبت‌شده")
            : L("Not registered", "ثبت‌نشده");
        CurrentModeText = next.Mode switch
        {
            GlobalOperatingModeDto.Enabled => L("Enabled", "فعال"),
            GlobalOperatingModeDto.Paused => L("Paused", "مکث"),
            GlobalOperatingModeDto.Disabled => L("Disabled", "غیرفعال"),
            _ => L("Unknown", "نامشخص"),
        };

        RefreshVisibleDevices(next);
        if (confirmsAgentAvailability)
        {
            UpdateDeviceSelectionFeedback(next);
        }
        else
        {
            OnPropertyChanged(nameof(DeviceSelectionStatusText));
        }
        OnPropertyChanged(nameof(SelectedDevice));
        OnPropertyChanged(nameof(SelectedDeviceDetail));
        if (selectedDevice is not null &&
            !string.Equals(lastLayoutDeviceId, selectedDevice.Id, StringComparison.Ordinal) &&
            KeyboardLayouts.FirstOrDefault(layout => layout.Id == selectedDevice.LayoutId) is { } assignedLayout &&
            selectedLayout?.Id != assignedLayout.Id)
        {
            selectedLayout = assignedLayout;
            OnPropertyChanged(nameof(SelectedLayout));
            ApplyLayout(assignedLayout.Definition);
        }
        lastLayoutDeviceId = selectedDevice?.Id;

        ApplyBindings(next.Bindings);

        CaptureSummary = next.IsCaptureActive
            ? L(
                "Listening… press Numpad 1 on the selected keyboard.",
                "در حال دریافت… روی کیبورد انتخاب‌شده Numpad 1 را فشار دهید.")
            : next.CapturedKey is { } captured
                ? FormatKey(captured)
                : L("No key captured.", "هنوز کلیدی دریافت نشده است.");
        DiagnosticDeviceText = selectedDevice?.DisplayText ?? L("None", "هیچ‌کدام");
        LastKeyText = next.Diagnostics.LastKeyEvent is { } lastKey
            ? FormatKey(lastKey)
            : L("None", "هیچ‌کدام");
        QueueText = isPersian
            ? $"{next.Diagnostics.QueueLength} ورودی · {next.Diagnostics.ActionQueueLength} عملیات · " +
              $"{next.Diagnostics.DroppedInputEvents + next.Diagnostics.DroppedActions} حذف‌شده"
            : $"{next.Diagnostics.QueueLength} input · {next.Diagnostics.ActionQueueLength} actions · " +
              $"{next.Diagnostics.DroppedInputEvents + next.Diagnostics.DroppedActions} dropped";
        LastActionText = next.Diagnostics.LastActionResult is { } result
            ? $"{result.Status}: {result.Message}"
            : L("None", "هیچ‌کدام");
        RecentErrorText = next.Diagnostics.RecentError ?? L("None", "هیچ‌کدام");
        ApplyDeviceIdentification(next);
        RaiseDeviceDependentCommandStates();
        cancelCaptureCommand.RaiseCanExecuteChanged();
        identifyDeviceCommand.RaiseCanExecuteChanged();
        saveBindingCommand.RaiseCanExecuteChanged();
        ApplyKeyboardSnapshot(next);
        UpdateComposerSelection();
        OnPropertyChanged(nameof(CaptureCountdownText));
        if (confirmsAgentAvailability)
        {
            SetAgentAvailability(isAvailable: true);
        }
    }

    private void ApplyAutomationSnapshot(AutomationCatalogDto? automation)
    {
        var preferredProfileId = selectedAutomationProfile?.Id ?? automation?.SelectedProfileId;
        var preferredLayerId = selectedAutomationLayer?.Id;
        AutomationProfiles.Clear();
        if (automation is not null)
        {
            foreach (var profile in automation.Profiles)
            {
                AutomationProfiles.Add(new AutomationProfileViewModel(profile));
            }
        }

        selectedAutomationProfile = AutomationProfiles.FirstOrDefault(profile => profile.Id == preferredProfileId) ??
            AutomationProfiles.FirstOrDefault(profile => profile.Id == automation?.SelectedProfileId) ??
            AutomationProfiles.FirstOrDefault();
        selectedAutomationLayer = selectedAutomationProfile?.Layers.FirstOrDefault(layer => layer.Id == preferredLayerId) ??
            selectedAutomationProfile?.Layers.FirstOrDefault(layer => layer.IsActive) ??
            (selectedAutomationProfile is { Layers.Count: > 0 } ? selectedAutomationProfile.Layers[0] : null);
        OnPropertyChanged(nameof(SelectedAutomationProfile));
        OnPropertyChanged(nameof(SelectedAutomationLayer));
        RaiseAutomationCommandStates();
    }

    private void ApplyBindings(IReadOnlyList<BindingDto> nextBindings)
    {
        if (Bindings.Count == nextBindings.Count &&
            Bindings.Select((binding, index) => binding.Matches(nextBindings[index])).All(matches => matches))
        {
            return;
        }

        Bindings.Clear();
        foreach (var binding in nextBindings)
        {
            Bindings.Add(new BindingViewModel(binding));
        }
    }

    private void UpdateDeviceSelectionFeedback(AgentSnapshotDto next)
    {
        if (selectionFailureNeedsRefresh)
        {
            selectionFailureNeedsRefresh = false;
            OnPropertyChanged(nameof(DeviceSelectionStatusText));
            return;
        }

        if (deviceSelectionFeedbackState == DeviceSelectionFeedbackState.Pending)
        {
            if (!string.Equals(next.SelectedDeviceId, pendingSelectedDeviceId, StringComparison.Ordinal))
            {
                return;
            }

            pendingSelectedDeviceId = null;
            pendingSelectedDeviceName = null;
            deviceSelectionFeedbackState = DeviceSelectionFeedbackState.Confirmed;
        }
        else if (deviceSelectionFeedbackState is DeviceSelectionFeedbackState.Idle or
                 DeviceSelectionFeedbackState.Confirmed or DeviceSelectionFeedbackState.Unavailable)
        {
            deviceSelectionFeedbackState = selectedDevice is null
                ? DeviceSelectionFeedbackState.Idle
                : DeviceSelectionFeedbackState.Confirmed;
        }

        OnPropertyChanged(nameof(DeviceSelectionStatusText));
    }

    private void RaiseDeviceDependentCommandStates()
    {
        OnPropertyChanged(nameof(QuickSetupReadinessText));
        ((AsyncRelayCommand)EnableCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)PauseCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)DisableCommand).RaiseCanExecuteChanged();
        toggleGlobalKeyOverrideCommand.RaiseCanExecuteChanged();
        startCaptureCommand.RaiseCanExecuteChanged();
        cancelCaptureCommand.RaiseCanExecuteChanged();
        RaiseBindingMutationCommandStates();
        RaiseDeviceSettingsMutationCommandStates();
        RaiseDeviceScanCommandStates();
    }

    internal void SetAgentAvailability(bool isAvailable)
    {
        IsAgentAvailable = isAvailable;
        AgentConnectionText = isAvailable
            ? L("Agent connected", "Agent متصل است")
            : L("Agent unavailable", "Agent در دسترس نیست");
        if (lastAgentAvailability == isAvailable)
        {
            return;
        }

        lastAgentAvailability = isAvailable;
        if (!isAvailable)
        {
            if (deviceSelectionFeedbackState == DeviceSelectionFeedbackState.Pending)
            {
                Interlocked.Increment(ref deviceSelectionAttempt);
            }

            pendingSelectedDeviceId = null;
            pendingSelectedDeviceName = null;
            selectionFailureNeedsRefresh = false;
            deviceSelectionFeedbackState = DeviceSelectionFeedbackState.Unavailable;
            selectedDevice = Devices.FirstOrDefault(device =>
                string.Equals(device.Id, snapshot?.SelectedDeviceId, StringComparison.Ordinal));
            isIdentifyingDevice = false;
            foreach (var key in KeyboardKeys)
            {
                key.IsPressed = false;
            }

            DeviceIdentificationText = L(
                "Press identify, then press one key on the keyboard you want to use.",
                "شناسایی را بزنید، سپس روی کیبورد موردنظر یک کلید فشار دهید.");
            CaptureSummary = L(
                "Capture unavailable until the Agent reconnects.",
                "دریافت تا اتصال دوبارهٔ Agent در دسترس نیست.");
            OnPropertyChanged(nameof(SelectedDevice));
            OnPropertyChanged(nameof(SelectedDeviceDetail));
            OnPropertyChanged(nameof(DeviceSelectionStatusText));
            OnPropertyChanged(nameof(CaptureCountdownText));
        }

        RaiseDeviceDependentCommandStates();
        AgentAvailabilityChanged?.Invoke(isAvailable);
    }

    private async Task LoadLayoutsAsync()
    {
        var layouts = await layoutRepository.GetBuiltInAsync(lifetimeCancellation.Token);
        KeyboardLayouts.Clear();
        foreach (var layout in layouts)
        {
            KeyboardLayouts.Add(new KeyboardLayoutOptionViewModel(layout));
        }

        SelectedLayout = KeyboardLayouts.FirstOrDefault();
    }

    private void ApplyLayout(KeyboardLayoutDefinition layout)
    {
        SelectedKeyboardKey = null;
        KeyboardKeys.Clear();
        foreach (var key in layout.Keys)
        {
            KeyboardKeys.Add(new KeyboardKeyViewModel(key));
        }

        KeyboardCanvasWidth = layout.WidthUnits * 68;
        KeyboardCanvasHeight = layout.HeightUnits * 68;
        OnPropertyChanged(nameof(DesignerStatusText));
    }

    private void ApplyKeyboardSnapshot(AgentSnapshotDto next)
    {
        var selectedId = next.SelectedDeviceId;
        var pressedIdentities = next.Diagnostics.PressedKeys
            .Where(key => string.Equals(key.DeviceId, selectedId, StringComparison.Ordinal))
            .Select(key => (key.ScanCode, key.IsExtended))
            .ToHashSet();

        foreach (var key in KeyboardKeys)
        {
            key.IsPressed = IsLiveInputMonitoringEnabled &&
                            pressedIdentities.Contains((key.Definition.ScanCode, key.Definition.IsExtended));
            var keyBindings = next.Bindings.Where(binding =>
                    binding.Trigger.ScanCode == key.Definition.ScanCode &&
                    binding.Trigger.IsExtended == key.Definition.IsExtended)
                .ToArray();
            key.IsAssigned = keyBindings.Length > 0;
            key.SetAssignmentVisual(
                FormatKeycapAction(keyBindings),
                FormatKeycapBadge(keyBindings),
                keyBindings.Length > 0 && keyBindings.All(binding => !binding.IsEnabled));
        }

        if (next.Diagnostics.LastNonRepeatKeyDownSequence > lastHandledKeyDownSequence &&
            next.Diagnostics.LastNonRepeatKeyDown is { } lastDown &&
            string.Equals(lastDown.DeviceId, selectedId, StringComparison.Ordinal))
        {
            lastHandledKeyDownSequence = next.Diagnostics.LastNonRepeatKeyDownSequence;
            if (IsLiveInputMonitoringEnabled)
            {
                var matching = FindKey(lastDown);
                if (matching is null)
                {
                    if (!UnmappedKeys.Any(item =>
                            item.KeyEvent.ScanCode == lastDown.ScanCode &&
                            item.KeyEvent.IsExtended == lastDown.IsExtended))
                    {
                        if (UnmappedKeys.Count == 16)
                        {
                            UnmappedKeys.RemoveAt(0);
                        }

                        UnmappedKeys.Add(new UnmappedKeyViewModel(lastDown));
                    }
                }
                else
                {
                    identifiedKeyCount++;
                }
            }
        }

        if (next.CapturedKey is { } captured && captured.Timestamp != lastHandledCaptureTimestamp)
        {
            lastHandledCaptureTimestamp = captured.Timestamp;
            if (FindKey(captured) is { } capturedKey)
            {
                SelectedKeyboardKey = capturedKey;
            }
        }

        RefreshSelectedEditor();
        OnPropertyChanged(nameof(CaptureCountdownText));
        OnPropertyChanged(nameof(DesignerStatusText));
    }

    private KeyboardKeyViewModel? FindKey(NormalizedKeyEventDto keyEvent) => KeyboardKeys.FirstOrDefault(key =>
        key.Definition.ScanCode == keyEvent.ScanCode &&
        key.Definition.IsExtended == keyEvent.IsExtended &&
        key.Definition.VirtualKeys.Contains(keyEvent.VirtualKey));

    private void SelectKeyboardKey(object? parameter)
    {
        if (parameter is KeyboardKeyViewModel key)
        {
            SelectedKeyboardKey = key;
        }
    }

    private Task<bool> SaveVisualBindingAsync() =>
        SaveVisualBindingAsync(BindingActionKindDto.Notepad, null, null, null);

    private async Task<bool> ChooseAndSaveApplicationAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = L("Choose an application for the selected key", "انتخاب برنامه برای کلید انتخاب‌شده"),
            Filter = L("Applications (*.exe)|*.exe", "برنامه‌ها (*.exe)|*.exe"),
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false,
            DereferenceLinks = true,
        };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true)
        {
            return false;
        }

        return await SaveVisualBindingAsync(BindingActionKindDto.Application, dialog.FileName, null, null);
    }

    private async Task<bool> ChooseAndSaveAudioAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = L("Choose an audio file for the selected key", "انتخاب فایل صوتی برای کلید انتخاب‌شده"),
            Filter = L(
                "Audio files (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma",
                "فایل‌های صوتی (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma"),
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false,
            DereferenceLinks = true,
        };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true)
        {
            return false;
        }

        return await SaveVisualBindingAsync(
            BindingActionKindDto.Audio,
            executablePath: null,
            audioFilePath: dialog.FileName,
            textValue: null);
    }

    private async Task<bool> SaveTextBindingAsync()
    {
        var saved = await SaveVisualBindingAsync(
            BindingActionKindDto.Text,
            null,
            null,
            TextToInsert,
            KeyTransitionDto.Up);
        if (saved)
        {
            SelectedVisualTransition = KeyTransitionDto.Up;
        }

        return saved;
    }

    private async Task<bool> SaveWebsiteBindingAsync()
    {
        if (!ApprovedWebsitePolicy.TryNormalize(WebsiteUrl, out var normalizedUrl))
        {
            return false;
        }

        var saved = await SaveVisualBindingAsync(
            BindingActionKindDto.Website,
            executablePath: null,
            audioFilePath: null,
            textValue: null,
            websiteUrl: normalizedUrl);
        if (saved)
        {
            WebsiteUrl = normalizedUrl;
        }

        return saved;
    }

    private bool CanAddSequenceStep() => SequenceSteps.Count < SequenceAction.MaximumActionCount;

    private bool IsTextToInsertValid() =>
        !string.IsNullOrWhiteSpace(TextToInsert) &&
        TextToInsert.Length <= InsertTextAction.MaximumTextLength &&
        !TextToInsert.Any(char.IsControl);

    private void AddSequenceTextStep()
    {
        if (!IsTextToInsertValid())
        {
            return;
        }

        var actions = SequenceSteps.Select(step => step.Action).ToList();
        actions.Insert(0, new SequenceActionDto(BindingActionKindDto.Text, TextValue: TextToInsert));
        ReplaceSequenceSteps(actions);
    }

    private bool TryGetSequenceDelay(out int milliseconds) =>
        int.TryParse(SequenceDelayText, out milliseconds) &&
        milliseconds is >= DelayAction.MinimumMilliseconds and <= DelayAction.MaximumMilliseconds;

    private bool CanAddSequenceDelay() =>
        CanAddSequenceStep() &&
        TryGetSequenceDelay(out var milliseconds) &&
        SequenceSteps.Sum(step => step.Action.DelayMilliseconds ?? 0) + milliseconds <=
            SequenceAction.MaximumTotalDelayMilliseconds;

    private void AddSequenceDelayStep()
    {
        if (CanAddSequenceDelay() && TryGetSequenceDelay(out var milliseconds))
        {
            AddSequenceStep(new SequenceActionDto(
                BindingActionKindDto.Delay,
                DelayMilliseconds: milliseconds));
        }
    }

    private void ChooseSequenceApplicationStep()
    {
        var dialog = new OpenFileDialog
        {
            Title = L("Choose an application sequence step", "انتخاب برنامه برای مرحلهٔ توالی"),
            Filter = L("Applications (*.exe)|*.exe", "برنامه‌ها (*.exe)|*.exe"),
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false,
            DereferenceLinks = true,
        };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) == true)
        {
            AddSequenceStep(new SequenceActionDto(
                BindingActionKindDto.Application,
                ExecutablePath: dialog.FileName));
        }
    }

    private void ChooseSequenceAudioStep()
    {
        var dialog = new OpenFileDialog
        {
            Title = L("Choose an audio sequence step", "انتخاب صدا برای مرحلهٔ توالی"),
            Filter = L(
                "Audio files (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma",
                "فایل‌های صوتی (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma"),
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false,
            DereferenceLinks = true,
        };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) == true)
        {
            AddSequenceStep(new SequenceActionDto(
                BindingActionKindDto.Audio,
                AudioFilePath: dialog.FileName));
        }
    }

    private void AddSequenceStep(SequenceActionDto action)
    {
        if (!CanAddSequenceStep())
        {
            return;
        }

        ReplaceSequenceSteps(SequenceSteps.Select(step => step.Action).Append(action));
    }

    private void RemoveSequenceStep(object? parameter)
    {
        if (parameter is not SequenceStepViewModel step)
        {
            return;
        }

        ReplaceSequenceSteps(SequenceSteps.Where(candidate => !ReferenceEquals(candidate, step)).Select(candidate => candidate.Action));
    }

    private void ReplaceSequenceSteps(IEnumerable<SequenceActionDto> actions)
    {
        var actionArray = actions.Take(SequenceAction.MaximumActionCount).ToArray();
        SequenceSteps.Clear();
        for (var index = 0; index < actionArray.Length; index++)
        {
            SequenceSteps.Add(new SequenceStepViewModel(
                index + 1,
                actionArray[index],
                FormatSequenceAction(actionArray[index])));
        }

        OnPropertyChanged(nameof(SequenceStatusText));
        addSequenceNotepadCommand.RaiseCanExecuteChanged();
        addSequenceApplicationCommand.RaiseCanExecuteChanged();
        addSequenceAudioCommand.RaiseCanExecuteChanged();
        addSequenceTextCommand.RaiseCanExecuteChanged();
        addSequenceDelayCommand.RaiseCanExecuteChanged();
        clearSequenceCommand.RaiseCanExecuteChanged();
        saveSequenceCommand.RaiseCanExecuteChanged();
    }

    private string FormatSequenceAction(SequenceActionDto action) => action.ActionKind switch
    {
        BindingActionKindDto.Notepad => L("Open Notepad", "باز کردن Notepad"),
        BindingActionKindDto.Application => L(
            $"Open {Path.GetFileNameWithoutExtension(action.ExecutablePath)}",
            $"باز کردن {Technical(Path.GetFileNameWithoutExtension(action.ExecutablePath) ?? string.Empty)}"),
        BindingActionKindDto.Audio => L(
            $"Play {Path.GetFileName(action.AudioFilePath)}",
            $"پخش {Technical(Path.GetFileName(action.AudioFilePath) ?? string.Empty)}"),
        BindingActionKindDto.Text => L(
            $"Type: {CreateSequenceTextPreview(action.TextValue)}",
            $"نوشتن: {CreateSequenceTextPreview(action.TextValue)}"),
        BindingActionKindDto.Delay => L(
            $"Wait {action.DelayMilliseconds} ms",
            $"انتظار {Technical($"{action.DelayMilliseconds} ms")}"),
        _ => L("Unsupported action", "عملیات پشتیبانی‌نشده"),
    };

    private static string CreateSequenceTextPreview(string? value)
    {
        const int maximumPreviewLength = 42;
        if (string.IsNullOrEmpty(value) || value.Length <= maximumPreviewLength)
        {
            return value ?? string.Empty;
        }

        return value[..maximumPreviewLength] + "…";
    }

    private async Task<bool> SaveSequenceBindingAsync()
    {
        var actions = SequenceSteps.Select(step => step.Action).ToArray();
        if (actions.Length is < SequenceAction.MinimumActionCount or > SequenceAction.MaximumActionCount)
        {
            return false;
        }

        var startsWithText = actions[0].ActionKind == BindingActionKindDto.Text;
        var saved = await SaveVisualBindingAsync(
            BindingActionKindDto.Sequence,
            executablePath: null,
            audioFilePath: null,
            textValue: null,
            transitionOverride: startsWithText ? KeyTransitionDto.Up : SelectedVisualTransition,
            sequenceActions: actions);
        if (saved && startsWithText)
        {
            SelectedVisualTransition = KeyTransitionDto.Up;
        }

        return saved;
    }

    private async Task<bool> SaveVisualBindingAsync(
        BindingActionKindDto actionKind,
        string? executablePath,
        string? audioFilePath,
        string? textValue,
        KeyTransitionDto? transitionOverride = null,
        IReadOnlyList<SequenceActionDto>? sequenceActions = null,
        string? websiteUrl = null,
        string? mediaReferenceId = null,
        LocalMediaKindDto? mediaKind = null)
    {
        if (snapshot?.SelectedDeviceId is not { } deviceId || SelectedKeyboardKey is not { } key)
        {
            return false;
        }

        var existing = FindSelectedBinding();
        var binding = new BindingDto(
            existing?.Id ?? Guid.NewGuid(),
            deviceId,
            new KeyTriggerDto(
                key.Definition.ScanCode,
                key.Definition.VirtualKeys[0],
                key.Definition.IsExtended,
                transitionOverride ?? SelectedVisualTransition,
                KeyModifiersDto.None),
            actionKind,
            IsVisualBindingEnabled,
            AllowRepeat: false,
            ExecutablePath: executablePath,
            AudioFilePath: audioFilePath,
            TextValue: textValue,
            SequenceActions: sequenceActions,
            WebsiteUrl: websiteUrl,
            MediaReferenceId: mediaReferenceId,
            MediaKind: mediaKind);
        var requestKind = actionKind switch
        {
            BindingActionKindDto.Notepad => AgentRequestKind.SaveNotepadBinding,
            BindingActionKindDto.Application => AgentRequestKind.SaveApplicationBinding,
            BindingActionKindDto.Audio => AgentRequestKind.SaveAudioBinding,
            BindingActionKindDto.Text => AgentRequestKind.SaveTextBinding,
            BindingActionKindDto.Sequence => AgentRequestKind.SaveSequenceBinding,
            BindingActionKindDto.Website => AgentRequestKind.SaveWebsiteBinding,
            BindingActionKindDto.ControlledMedia => AgentRequestKind.SaveControlledMediaBinding,
            BindingActionKindDto.NotepadText => AgentRequestKind.SaveNotepadTextBinding,
            _ => throw new InvalidOperationException("Unsupported binding action."),
        };
        return await ExecuteBindingMutationAsync(CreateRequest(requestKind) with { Binding = binding });
    }

    internal Task<bool> AssignControlledMediaToSelectedKeyAsync(
        string mediaReferenceId,
        KeyDeckStudio.Core.Media.LocalMediaKind mediaKind) =>
        SaveVisualBindingAsync(
            BindingActionKindDto.ControlledMedia,
            executablePath: null,
            audioFilePath: null,
            textValue: null,
            mediaReferenceId: mediaReferenceId,
            mediaKind: mediaKind == KeyDeckStudio.Core.Media.LocalMediaKind.Audio
                ? LocalMediaKindDto.Audio
                : LocalMediaKindDto.Video);

    private async Task DeleteVisualBindingAsync()
    {
        if (FindSelectedBinding() is not { } binding)
        {
            return;
        }

        await ExecuteBindingMutationAsync(CreateRequest(AgentRequestKind.DeleteBinding) with { BindingId = binding.Id });
    }

    private BindingDto? FindSelectedBinding()
    {
        if (snapshot is null || SelectedKeyboardKey is not { } key)
        {
            return null;
        }

        return snapshot.Bindings.FirstOrDefault(binding =>
            binding.Trigger.ScanCode == key.Definition.ScanCode &&
            binding.Trigger.IsExtended == key.Definition.IsExtended);
    }

    private void RefreshSelectedEditor()
    {
        OnPropertyChanged(nameof(SelectedKeyBindingText));
        OnPropertyChanged(nameof(SelectedKeyActionText));
        deleteVisualBindingCommand.RaiseCanExecuteChanged();
    }

    private string FormatBindingAction(BindingDto binding) =>
        binding.ActionKind switch
        {
            BindingActionKindDto.Notepad => "Notepad",
            BindingActionKindDto.Application =>
                Path.GetFileNameWithoutExtension(binding.ExecutablePath) is { Length: > 0 } applicationName
                    ? applicationName
                    : L("selected application", "برنامهٔ انتخاب‌شده"),
            BindingActionKindDto.Audio =>
                Path.GetFileName(binding.AudioFilePath) is { Length: > 0 } audioName
                    ? L($"Play {audioName}", $"پخش {Technical(audioName)}")
                    : L("selected audio", "صدای انتخاب‌شده"),
            BindingActionKindDto.Text => L("Insert approved text", "درج متن تأییدشده"),
            BindingActionKindDto.NotepadText => L(
                "Write approved text in new Notepad",
                "نوشتن متن تأییدشده در Notepad تازه"),
            BindingActionKindDto.Website =>
                Uri.TryCreate(binding.WebsiteUrl, UriKind.Absolute, out var websiteUri)
                    ? L($"Open {websiteUri.Host}", $"باز کردن {Technical(websiteUri.Host)}")
                    : L("approved website", "وب‌سایت تأییدشده"),
            BindingActionKindDto.Sequence => L(
                $"Sequence · {binding.SequenceActions?.Count ?? 0} actions",
                $"توالی · {binding.SequenceActions?.Count ?? 0} عملیات"),
            BindingActionKindDto.ControlledMedia => L(
                $"Controlled media · {binding.MediaReferenceId} · playback pending",
                $"رسانهٔ کنترل‌شده · {Technical(binding.MediaReferenceId ?? string.Empty)} · پخش در انتظار فعال‌سازی"),
            _ => L("unsupported action", "عملیات پشتیبانی‌نشده"),
        };

    private string? FormatKeycapAction(BindingDto[] bindings)
    {
        if (bindings.Length == 0)
        {
            return null;
        }

        if (bindings.Length > 1)
        {
            return L($"{bindings.Length} bindings", $"{bindings.Length} اتصال");
        }

        return bindings[0].ActionKind switch
        {
            BindingActionKindDto.Notepad => "Notepad",
            BindingActionKindDto.Application =>
                Path.GetFileNameWithoutExtension(bindings[0].ExecutablePath) is { Length: > 0 } applicationName
                    ? applicationName
                    : L("Application", "برنامه"),
            BindingActionKindDto.Audio => L("Audio", "صدا"),
            BindingActionKindDto.Text => L("Text", "متن"),
            BindingActionKindDto.NotepadText => L("Notepad text", "متن Notepad"),
            BindingActionKindDto.Website => L("Website", "وب‌سایت"),
            BindingActionKindDto.Sequence => L("Sequence", "توالی"),
            BindingActionKindDto.ControlledMedia => L("Media", "رسانه"),
            _ => L("Unsupported", "پشتیبانی‌نشده"),
        };
    }

    private static string? FormatKeycapBadge(BindingDto[] bindings)
    {
        if (bindings.Length == 0)
        {
            return null;
        }

        if (bindings.All(binding => !binding.IsEnabled))
        {
            return "OFF";
        }

        if (bindings.Length > 1)
        {
            return bindings.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return bindings[0].ActionKind == BindingActionKindDto.Sequence &&
               bindings[0].SequenceActions is { Count: > 1 } actions
            ? actions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;
    }

    private void GenerateSmartActionProposal()
    {
        var result = DeterministicSmartActionParser.Parse(SmartActionPrompt);
        smartProposal = result.Proposal;
        if (result.Proposal is { } proposal)
        {
            (SmartProposalTitle, SmartProposalDetail) = proposal.Kind switch
            {
                SmartActionProposalKind.Notepad =>
                    (L("Open Notepad", "باز کردن Notepad"),
                     L("Built-in approved action · no arguments and no generated command.",
                       "عملیات داخلی تأییدشده · بدون آرگومان و بدون فرمان تولیدشده.")),
                SmartActionProposalKind.Application =>
                    (L("Open an approved application", "باز کردن برنامهٔ تأییدشده"),
                     L("Confirmation opens the local application picker. The selected executable is validated before saving.",
                       "پس از تأیید، انتخاب‌گر محلی باز می‌شود و فایل اجرایی پیش از ذخیره اعتبارسنجی می‌شود.")),
                SmartActionProposalKind.Audio =>
                    (L("Play an approved audio file", "پخش فایل صوتی تأییدشده"),
                     L("Confirmation opens the bounded local audio picker for WAV, MP3, or WMA files.",
                       "پس از تأیید، انتخاب‌گر محدود فایل‌های WAV، MP3 یا WMA باز می‌شود.")),
                SmartActionProposalKind.Text =>
                    (L("Insert explicit text", "درج متن صریح"),
                     L($"Reviewed text preview: {proposal.TextValue}", $"پیش‌نمایش متن بررسی‌شده: {proposal.TextValue}")),
                SmartActionProposalKind.Website =>
                    (L("Open a reviewed website", "باز کردن وب‌سایت بررسی‌شده"),
                     L($"Explicit HTTPS address: {proposal.WebsiteUrl}", $"نشانی صریح HTTPS: {proposal.WebsiteUrl}")),
                SmartActionProposalKind.NotepadText =>
                    (L("Open Notepad and write reviewed text", "باز کردن Notepad و نوشتن متن بررسی‌شده"),
                     L(
                         $"Target: the exact new Notepad window · Text: {proposal.TextValue}\nForeground focus is not required.",
                         $"هدف: دقیقاً پنجرهٔ تازهٔ Notepad · متن: {proposal.TextValue}\nتمرکز پنجرهٔ جلویی لازم نیست.")),
                _ => throw new InvalidOperationException("The local planner returned an unsupported proposal."),
            };
            SmartProposalStatus = L("READY TO ADD", "آمادهٔ افزودن");
        }
        else
        {
            SmartProposalTitle = result.Status switch
            {
                SmartActionParseStatus.TextValueRequired => L("Explicit text required", "متن دقیق لازم است"),
                SmartActionParseStatus.InvalidTextValue => L("Text is outside the safe boundary", "متن خارج از محدودهٔ امن است"),
                SmartActionParseStatus.PromptTooLong => L("Request is too long", "درخواست بیش‌ازحد طولانی است"),
                SmartActionParseStatus.InvalidWebsiteUrl => L("A safe HTTPS address is required", "نشانی امن HTTPS لازم است"),
                SmartActionParseStatus.AmbiguousSequenceOrder => L("The step order is unclear", "ترتیب مراحل روشن نیست"),
                _ => L("More detail required", "جزئیات بیشتری لازم است"),
            };
            SmartProposalDetail = result.Status switch
            {
                SmartActionParseStatus.TextValueRequired =>
                    L(
                        "Put the exact text after a colon or inside quotation marks. Example: بنویس: سلام دنیا",
                        "متن دقیق را پس از دونقطه یا داخل گیومه قرار دهید؛ نمونه: بنویس: سلام دنیا"),
                SmartActionParseStatus.InvalidTextValue =>
                    L(
                        "Use one non-empty line with at most 500 characters and no control characters.",
                        "یک خط غیرخالی با حداکثر ۵۰۰ نویسه و بدون نویسهٔ کنترلی وارد کنید."),
                SmartActionParseStatus.PromptTooLong =>
                    L(
                        $"Keep the request under {DeterministicSmartActionParser.MaximumPromptLength} characters.",
                        $"درخواست باید کمتر از {DeterministicSmartActionParser.MaximumPromptLength} نویسه باشد."),
                SmartActionParseStatus.InvalidWebsiteUrl =>
                    L(
                        "Provide one complete credential-free HTTPS address. HTTP and addresses containing a username or password are rejected.",
                        "یک نشانی کامل HTTPS و بدون نام کاربری یا گذرواژه وارد کنید؛ HTTP و نشانی‌های دارای اطلاعات ورود رد می‌شوند."),
                SmartActionParseStatus.AmbiguousSequenceOrder =>
                    L(
                        "Say explicitly: open Notepad, then type the exact text after a colon or inside quotation marks.",
                        "صریح بنویسید: ابتدا Notepad را باز کن، سپس متن دقیق را پس از دونقطه یا داخل گیومه بنویس."),
                _ =>
                    L(
                        "Describe one supported result: open Notepad, choose an application, play audio, insert explicit text, or open an explicit HTTPS website.",
                        "یک نتیجهٔ پشتیبانی‌شده را توضیح دهید: بازکردن Notepad، انتخاب برنامه، پخش صدا، درج متن صریح یا بازکردن یک وب‌سایت HTTPS صریح."),
            };
            SmartProposalStatus = L("SAFE HOLD", "توقف امن");
        }

        applySmartProposalCommand.RaiseCanExecuteChanged();
    }

    private void RaiseBindingMutationCommandStates()
    {
        saveBindingCommand.RaiseCanExecuteChanged();
        deleteBindingCommand.RaiseCanExecuteChanged();
        saveVisualBindingCommand.RaiseCanExecuteChanged();
        saveApplicationBindingCommand.RaiseCanExecuteChanged();
        saveAudioBindingCommand.RaiseCanExecuteChanged();
        saveTextBindingCommand.RaiseCanExecuteChanged();
        saveWebsiteBindingCommand.RaiseCanExecuteChanged();
        deleteVisualBindingCommand.RaiseCanExecuteChanged();
        applySmartProposalCommand.RaiseCanExecuteChanged();
        saveSequenceCommand.RaiseCanExecuteChanged();
    }

    private void RaiseDeviceSettingsMutationCommandStates()
    {
        renameDeviceCommand.RaiseCanExecuteChanged();
        assignLayoutCommand.RaiseCanExecuteChanged();
    }

    private void RaiseDeviceScanCommandStates()
    {
        refreshCommand.RaiseCanExecuteChanged();
        identifyDeviceCommand.RaiseCanExecuteChanged();
        selectDeviceCardCommand.RaiseCanExecuteChanged();
        identifyDeviceCardCommand.RaiseCanExecuteChanged();
    }

    private async Task ApplySmartProposalAsync()
    {
        if (smartProposal is not { } proposal)
        {
            return;
        }

        var saved = proposal.Kind switch
        {
            SmartActionProposalKind.Notepad => await SaveVisualBindingAsync(),
            SmartActionProposalKind.Application => await ChooseAndSaveApplicationAsync(),
            SmartActionProposalKind.Audio => await ChooseAndSaveAudioAsync(),
            SmartActionProposalKind.Text => await ApplySmartTextProposalAsync(proposal),
            SmartActionProposalKind.Website => await ApplySmartWebsiteProposalAsync(proposal),
            SmartActionProposalKind.NotepadText => await ApplySmartNotepadTextAsync(proposal),
            _ => false,
        };
        if (saved)
        {
            smartProposal = null;
            SmartProposalStatus = L("ADDED TO SELECTED KEY", "به کلید انتخاب‌شده افزوده شد");
            SmartProposalDetail = L(
                "The reviewed action is attached to the selected physical key.",
                "عملیات بررسی‌شده به کلید فیزیکی انتخاب‌شده متصل شد.");
        }
        else
        {
            SmartProposalStatus = L(
                "NOT ADDED · REVIEW OR SELECTION CANCELED",
                "افزوده نشد · بررسی یا انتخاب لغو شد");
        }

        applySmartProposalCommand.RaiseCanExecuteChanged();
    }

    private async Task<bool> ApplySmartWebsiteProposalAsync(SmartActionProposal proposal)
    {
        if (!ApprovedWebsitePolicy.TryNormalize(proposal.WebsiteUrl, out var normalizedUrl))
        {
            return false;
        }

        WebsiteUrl = normalizedUrl;
        return await SaveWebsiteBindingAsync();
    }

    private Task<bool> ApplySmartNotepadTextAsync(SmartActionProposal proposal)
    {
        if (proposal.TextValue is not { } textValue)
        {
            return Task.FromResult(false);
        }

        _ = new WriteNotepadTextAction(textValue);
        return SaveVisualBindingAsync(
            BindingActionKindDto.NotepadText,
            executablePath: null,
            audioFilePath: null,
            textValue: textValue);
    }

    private void UpdateComposerSelection()
    {
        var key = SelectedKeyboardKey;
        var deviceId = snapshot?.SelectedDeviceId;
        var virtualKey = key is { Definition.VirtualKeys.Count: > 0 }
            ? key.Definition.VirtualKeys[0]
            : (ushort)0;
        AutomationComposerPreview.SetSelectedKey(
            key is not null && !string.IsNullOrWhiteSpace(deviceId) && virtualKey > 0
                ? new AutomationKeySelection(
                    deviceId,
                    key.Definition.ScanCode,
                    virtualKey,
                    key.Definition.IsExtended)
                : null);
    }

    private async Task<bool> ApplySmartTextProposalAsync(SmartActionProposal proposal)
    {
        if (proposal.TextValue is not { } textValue)
        {
            return false;
        }

        TextToInsert = textValue;
        return await SaveTextBindingAsync();
    }

    private void ReplaceDevices(IReadOnlyList<DeviceDto> nextDevices)
    {
        if (Devices.Select(device => device.Id).SequenceEqual(nextDevices.Select(device => device.Id)))
        {
            foreach (var next in nextDevices)
            {
                Devices.First(device => device.Id == next.Id).Update(next);
            }

            ApplyMatchingEntryLabels();
            return;
        }

        Devices.Clear();
        foreach (var device in nextDevices)
        {
            Devices.Add(new DeviceViewModel(device));
        }

        ApplyMatchingEntryLabels();
    }

    private void RefreshVisibleDevices(AgentSnapshotDto next)
    {
        var selectedId = next.SelectedDeviceId;
        var presentedId = pendingSelectedDeviceId ?? selectedId;
        var visibleDevices = next.Devices
            .Where(device => ShowAuxiliaryDevices || !device.IsAuxiliary ||
                             string.Equals(device.Id, selectedId, StringComparison.Ordinal) ||
                             string.Equals(device.Id, presentedId, StringComparison.Ordinal))
            .ToArray();
        ReplaceDevices(visibleDevices);
        ApplyDeviceLayoutMetadata();
        selectedDevice = Devices.FirstOrDefault(device => device.Id == presentedId);
        OnPropertyChanged(nameof(SelectedDevice));
        OnPropertyChanged(nameof(SelectedDeviceDetail));
    }

    private void ApplyMatchingEntryLabels()
    {
        foreach (var group in Devices.GroupBy(device => (device.VendorId, device.ProductId)))
        {
            var entries = group.ToArray();
            for (var index = 0; index < entries.Length; index++)
            {
                entries[index].SetMatchingEntryPosition(index + 1, entries.Length);
            }
        }
    }

    private void ApplyDeviceLayoutMetadata()
    {
        foreach (var device in Devices)
        {
            var layout = KeyboardLayouts.FirstOrDefault(item => item.Id == device.LayoutId);
            device.SetLayoutMetadata(
                layout?.Definition.Name ?? device.LayoutId,
                layout?.Definition.Keys.Count ?? 0);
        }
    }

    private void IdentifyDeviceCard(object? parameter)
    {
        if (parameter is not DeviceViewModel device)
        {
            return;
        }

        SelectedDevice = device;
        BeginDeviceIdentification();
    }

    private void BeginDeviceIdentification()
    {
        if (snapshot is null || isIdentifyingDevice || isDeviceScanPending || !IsAgentAvailable)
        {
            return;
        }

        identifyAfterKeyDownSequence = snapshot.Diagnostics.LastNonRepeatKeyDownSequence;
        identifyExpiresAt = DateTimeOffset.UtcNow.AddSeconds(15);
        isIdentifyingDevice = true;
        Interlocked.Increment(ref identificationSessionCount);
        RaiseDeviceScanCommandStates();
        DeviceIdentificationText = L(
            "Listening for any keyboard · press one key within 15 seconds.",
            "در حال شناسایی کیبورد · تا ۱۵ ثانیه یک کلید را فشار دهید.");
    }

    private void ApplyDeviceIdentification(AgentSnapshotDto next)
    {
        if (!isIdentifyingDevice)
        {
            return;
        }

        if (next.Diagnostics.LastNonRepeatKeyDownSequence > identifyAfterKeyDownSequence &&
            next.Diagnostics.LastNonRepeatKeyDown is { } keyDown)
        {
            isIdentifyingDevice = false;
            RaiseDeviceScanCommandStates();
            if (Devices.FirstOrDefault(device => device.Id == keyDown.DeviceId) is { } identified)
            {
                DeviceIdentificationText = L(
                    $"Identified and selected: {identified.DisplayText}",
                    $"شناسایی و انتخاب شد: {Technical(identified.DisplayText)}");
                if (!string.Equals(next.SelectedDeviceId, identified.Id, StringComparison.Ordinal))
                {
                    SelectedDevice = identified;
                }
            }
            else
            {
                DeviceIdentificationText = L(
                    "The input was seen, but its keyboard is no longer connected.",
                    "ورودی دیده شد، اما کیبورد آن دیگر متصل نیست.");
            }

            return;
        }

        if (DateTimeOffset.UtcNow >= identifyExpiresAt)
        {
            isIdentifyingDevice = false;
            RaiseDeviceScanCommandStates();
            DeviceIdentificationText = L(
                "No key was detected. Start identification and try again.",
                "کلیدی تشخیص داده نشد؛ شناسایی را دوباره شروع کنید.");
        }
    }

    internal void ExpireDeviceIdentificationForSmokeTest()
    {
        if (isIdentifyingDevice)
        {
            identifyExpiresAt = DateTimeOffset.UtcNow.Subtract(TimeSpan.FromMilliseconds(1));
        }
    }

    private async Task RenameDeviceAsync()
    {
        if (SelectedDevice is not { } device)
        {
            return;
        }

        await ExecuteDeviceSettingsMutationAsync(CreateRequest(AgentRequestKind.RenameDevice) with
        {
            DeviceId = device.Id,
            Nickname = device.Nickname,
        });
    }

    private bool CanRenameSelectedDevice()
    {
        if (!HasConfirmedSelectedDevice || SelectedDevice is not { } device)
        {
            return false;
        }

        return device.Nickname is not { } nickname ||
               nickname.Length <= 64 && !nickname.Any(char.IsControl);
    }

    private async Task AssignLayoutAsync()
    {
        if (SelectedDevice is not { } device || SelectedLayout is not { } layout)
        {
            return;
        }

        await ExecuteDeviceSettingsMutationAsync(CreateRequest(AgentRequestKind.SetDeviceLayout) with
        {
            DeviceId = device.Id,
            LayoutId = layout.Id,
        });
    }

    private async Task<bool> ExecuteDeviceSettingsMutationAsync(AgentRequest request)
    {
        if (isDeviceSettingsMutationPending || !HasConfirmedSelectedDevice)
        {
            return false;
        }

        isDeviceSettingsMutationPending = true;
        Interlocked.Increment(ref deviceSettingsMutationRequestCount);
        RaiseDeviceSettingsMutationCommandStates();
        try
        {
            return await ExecuteRequestAsync(request);
        }
        finally
        {
            isDeviceSettingsMutationPending = false;
            RaiseDeviceSettingsMutationCommandStates();
        }
    }

    private static string FormatKey(NormalizedKeyEventDto keyEvent) => Technical(
        $"Device {ShortId(keyEvent.DeviceId)} · scan 0x{keyEvent.ScanCode:X2} · " +
        $"VK 0x{keyEvent.VirtualKey:X2} · extended {keyEvent.IsExtended} · {keyEvent.Transition}");

    private string L(string english, string persian) => isPersian ? persian : english;

    private static string Technical(string value) => $"\u2066{value}\u2069";

    private static string ShortId(string value) => value.Length <= 12 ? value : value[..12] + "…";

    private enum DeviceSelectionFeedbackState
    {
        Idle,
        Pending,
        Confirmed,
        Failed,
        Unavailable,
    }

    private static AgentRequest CreateRequest(AgentRequestKind kind) => new(
        PipeProtocolConstants.CurrentVersion,
        Guid.NewGuid(),
        kind);
}
