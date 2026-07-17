namespace KeyDeckStudio.Contracts;

/// <summary>
/// Defines version and size boundaries shared by the local named-pipe peers.
/// </summary>
public static class PipeProtocolConstants
{
    /// <summary>Current IPC schema version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Stable base name for the version-one Agent pipe.</summary>
    public const string PipeName = "KeyDeckStudio.Agent.v1";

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
}
