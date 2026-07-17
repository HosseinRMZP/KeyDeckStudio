using System.Diagnostics;

namespace KeyDeckStudio.Contracts;

/// <summary>
/// Resolves per-user process and IPC names. The optional instance identifier exists
/// for repository-local integration tests so they cannot attach to a normal Agent.
/// </summary>
public static class LocalInstanceNames
{
    /// <summary>Environment variable used to isolate a development or test instance.</summary>
    public const string InstanceIdEnvironmentVariable = "KEYDECKSTUDIO_INSTANCE_ID";

    /// <summary>Resolves the named-pipe name for the current process.</summary>
    /// <returns>The production name, or an isolated name when an instance ID is configured.</returns>
    public static string ResolvePipeName() =>
        CreatePipeName(Environment.GetEnvironmentVariable(InstanceIdEnvironmentVariable));

    /// <summary>Creates a named-pipe name for an explicit optional instance ID.</summary>
    /// <param name="instanceId">A validated test/development instance ID, or null for production.</param>
    /// <returns>A bounded local pipe name.</returns>
    public static string CreatePipeName(string? instanceId)
    {
        var validated = ValidateInstanceId(instanceId);
        using var currentProcess = Process.GetCurrentProcess();
        var sessionScopedName = $"{PipeProtocolConstants.PipeName}.session_{currentProcess.SessionId}";
        return validated is null ? sessionScopedName : $"{sessionScopedName}.{validated}";
    }

    /// <summary>Resolves the single-instance mutex for the App or Agent.</summary>
    /// <param name="component">Exactly <c>App</c> or <c>Agent</c>.</param>
    /// <returns>A user-session mutex name isolated by the configured instance ID.</returns>
    public static string ResolveMutexName(string component) =>
        CreateMutexName(component, Environment.GetEnvironmentVariable(InstanceIdEnvironmentVariable));

    /// <summary>Creates a single-instance mutex name for an explicit optional instance ID.</summary>
    /// <param name="component">Exactly <c>App</c> or <c>Agent</c>.</param>
    /// <param name="instanceId">A validated test/development instance ID, or null for production.</param>
    /// <returns>A bounded user-session mutex name.</returns>
    public static string CreateMutexName(string component, string? instanceId)
    {
        var baseName = component switch
        {
            "App" => @"Local\KeyDeckStudio.App.v1",
            "Agent" => @"Local\KeyDeckStudio.Agent.v1",
            _ => throw new ArgumentException("Component must be App or Agent.", nameof(component)),
        };
        var validated = ValidateInstanceId(instanceId);
        return validated is null ? baseName : $"{baseName}.{validated}";
    }

    private static string? ValidateInstanceId(string? instanceId)
    {
        if (instanceId is null)
        {
            return null;
        }

        if (instanceId.Length is < 1 or > 64
            || instanceId.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            throw new ArgumentException(
                "Instance ID must contain 1-64 ASCII letters, digits, hyphens, or underscores.",
                nameof(instanceId));
        }

        return instanceId;
    }
}
