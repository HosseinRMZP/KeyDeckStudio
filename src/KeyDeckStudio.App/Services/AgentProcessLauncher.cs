using System.Diagnostics;
using System.IO;

namespace KeyDeckStudio.App.Services;

internal sealed class AgentProcessLauncher
{
    private readonly string applicationBaseDirectory = AppContext.BaseDirectory;

    public bool TryStartBuiltAgent(out string? error)
    {
        var executable = LocateAgentExecutable(applicationBaseDirectory);
        if (executable is null)
        {
            error = "Agent executable was not found. Build the full solution or start KeyDeckStudio.Agent first.";
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(executable)!,
            });
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            error = exception.Message;
            return false;
        }
    }

    internal static string? LocateAgentExecutable(string baseDirectory)
    {
        var colocated = Path.Combine(baseDirectory, "KeyDeckStudio.Agent.exe");
        if (File.Exists(colocated))
        {
            return colocated;
        }

        var targetDirectory = new DirectoryInfo(baseDirectory);
        var appOutputRoot = targetDirectory;
        while (appOutputRoot is not null &&
               !string.Equals(appOutputRoot.Name, "KeyDeckStudio.App", StringComparison.OrdinalIgnoreCase))
        {
            appOutputRoot = appOutputRoot.Parent;
        }

        var binDirectory = appOutputRoot?.Parent;
        if (appOutputRoot is null || binDirectory is null)
        {
            return null;
        }

        var relativeOutputPath = Path.GetRelativePath(appOutputRoot.FullName, targetDirectory.FullName);
        var developmentPath = Path.Combine(
            binDirectory.FullName,
            "KeyDeckStudio.Agent",
            relativeOutputPath,
            "KeyDeckStudio.Agent.exe");
        return File.Exists(developmentPath) ? developmentPath : null;
    }
}
