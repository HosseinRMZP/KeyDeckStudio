using System.Diagnostics;

namespace KeyDeckStudio.Windows.Processes;

internal sealed class SystemProcessStarter : IProcessStarter
{
    internal static SystemProcessStarter Instance { get; } = new();

    private SystemProcessStarter()
    {
    }

    public bool Start(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo);
        return process is not null;
    }
}
