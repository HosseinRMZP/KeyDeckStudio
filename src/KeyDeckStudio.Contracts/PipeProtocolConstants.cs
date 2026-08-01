namespace KeyDeckStudio.Contracts;

/// <summary>
/// Defines version and size boundaries shared by the local named-pipe peers.
/// </summary>
public static class PipeProtocolConstants
{
    /// <summary>Current IPC schema version.</summary>
    public const int CurrentVersion = 11;

    /// <summary>Stable base name for the current Agent pipe.</summary>
    public const string PipeName = "KeyDeckStudio.Agent.v11";

    /// <summary>Largest number of local profiles in one snapshot.</summary>
    public const int MaximumAutomationProfiles = 16;

    /// <summary>Largest number of local layers in one profile.</summary>
    public const int MaximumAutomationLayers = 16;

    /// <summary>Largest number of actions waiting for sequential execution.</summary>
    public const int MaximumPendingActions = 64;

    /// <summary>Largest number of leaf actions in one sequence.</summary>
    public const int MaximumSequenceActions = 8;

    /// <summary>Smallest accepted delay step in milliseconds.</summary>
    public const int MinimumDelayMilliseconds = 50;

    /// <summary>Largest accepted delay step in milliseconds.</summary>
    public const int MaximumDelayMilliseconds = 10_000;

    /// <summary>Largest combined delay accepted in one sequence.</summary>
    public const int MaximumSequenceDelayMilliseconds = 30_000;

    /// <summary>Largest accepted approved executable path.</summary>
    public const int MaximumExecutablePathLength = 1_024;

    /// <summary>Largest accepted normalized website address.</summary>
    public const int MaximumWebsiteUrlLength = 2_048;

    /// <summary>Largest accepted UTF-8 JSON message.</summary>
    public const int MaximumMessageBytes = 64 * 1024;

    /// <summary>Largest accepted stable device identifier.</summary>
    public const int MaximumDeviceIdLength = 512;

    /// <summary>Largest accepted diagnostic text field.</summary>
    public const int MaximumDiagnosticTextLength = 2_048;

    /// <summary>Largest accepted number of devices in one snapshot.</summary>
    public const int MaximumDevicesPerSnapshot = 128;

    /// <summary>Largest accepted number of bindings in one snapshot.</summary>
    public const int MaximumBindingsPerSnapshot = 256;

    /// <summary>Largest accepted current pressed-key state in one snapshot.</summary>
    public const int MaximumPressedKeysPerSnapshot = 64;

    /// <summary>Current schema of the additive local-workflow command payload.</summary>
    public const int LocalAutomationWorkflowSchemaVersion = 1;

    /// <summary>Largest transient intent accepted by the local-workflow command.</summary>
    public const int MaximumAutomationIntentTextLength = 2_000;

    /// <summary>Largest provider-authored automation preview summary.</summary>
    public const int MaximumAutomationSummaryLength = 1_000;

    /// <summary>Largest opaque reviewed resource reference.</summary>
    public const int MaximumAutomationReferenceLength = 128;
}
