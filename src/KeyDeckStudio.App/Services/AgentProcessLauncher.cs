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

    private static string? LocateAgentExecutable(string baseDirectory)
    {
        var colocated = Path.Combine(baseDirectory, "KeyDeckStudio.Agent.exe");
        if (File.Exists(colocated))
        {
            return colocated;
        }

        var targetDirectory = new DirectoryInfo(baseDirectory);
        var configurationDirectory = targetDirectory.Parent;
        var platformDirectory = configurationDirectory?.Parent;
        var projectDirectory = platformDirectory?.Parent;
        var binDirectory = projectDirectory?.Parent;
        if (configurationDirectory is null || platformDirectory is null || binDirectory is null)
        {
            return null;
        }

        var developmentPath = Path.Combine(
            binDirectory.FullName,
            "KeyDeckStudio.Agent",
            platformDirectory.Name,
            configurationDirectory.Name,
            targetDirectory.Name,
            "KeyDeckStudio.Agent.exe");
        return File.Exists(developmentPath) ? developmentPath : null;
    }
}
