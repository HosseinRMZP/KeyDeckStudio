using System.Diagnostics;

namespace KeyDeckStudio.Windows.Processes;

internal interface IProcessStarter
{
    bool Start(ProcessStartInfo startInfo);
}
