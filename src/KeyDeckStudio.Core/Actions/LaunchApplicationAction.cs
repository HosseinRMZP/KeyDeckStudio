using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.Actions;

/// <summary>
/// Defines a process launch using an executable and a separately represented argument list.
/// </summary>
public sealed class LaunchApplicationAction : BindingAction
{
    /// <summary>Maximum accepted executable-path length.</summary>
    public const int MaximumExecutablePathLength = 32_767;

    /// <summary>Maximum accepted number of process arguments.</summary>
    public const int MaximumArgumentCount = 128;

    /// <summary>Maximum accepted length of one argument.</summary>
    public const int MaximumArgumentLength = 4_096;

    /// <summary>
    /// Initializes a launch action.
    /// </summary>
    /// <param name="executablePath">Executable name or absolute executable path.</param>
    /// <param name="arguments">Arguments passed separately to the process launcher.</param>
    public LaunchApplicationAction(string executablePath, IEnumerable<string>? arguments = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(executablePath.Length, MaximumExecutablePathLength);

        var argumentArray = arguments?.ToArray() ?? [];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(argumentArray.Length, MaximumArgumentCount);

        foreach (var argument in argumentArray)
        {
            ArgumentNullException.ThrowIfNull(argument);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(argument.Length, MaximumArgumentLength);
        }

        ExecutablePath = executablePath;
        Arguments = new ReadOnlyCollection<string>(argumentArray);
    }

    /// <summary>Gets the executable name or path.</summary>
    public string ExecutablePath { get; }

    /// <summary>Gets the immutable, separately represented process arguments.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Creates the safe Phase 1 Notepad launch definition.</summary>
    /// <returns>A launch definition for the Windows Notepad executable.</returns>
    public static LaunchApplicationAction CreateNotepad() => new("notepad.exe");
}
