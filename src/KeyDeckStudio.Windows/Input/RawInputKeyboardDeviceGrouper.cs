using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Windows.Input;

internal static class RawInputKeyboardDeviceGrouper
{
    internal static GroupedRawInputKeyboards Group(
        IReadOnlyList<RawInputKeyboardDevice> interfaces,
        string? preferredDeviceId = null)
    {
        ArgumentNullException.ThrowIfNull(interfaces);

        var groups = new Dictionary<string, List<RawInputKeyboardDevice>>(StringComparer.Ordinal);
        foreach (var keyboardInterface in interfaces)
        {
            ArgumentNullException.ThrowIfNull(keyboardInterface);
            var key = keyboardInterface.ContainerId is { } containerId
                ? $"container:{containerId:D}"
                : $"interface:{keyboardInterface.Device.Id}";
            if (!groups.TryGetValue(key, out var members))
            {
                members = [];
                groups.Add(key, members);
            }

            members.Add(keyboardInterface);
        }

        var routedInterfaces = new List<RawInputKeyboardDevice>(interfaces.Count);
        var physicalDevices = new List<KeyboardDevice>(groups.Count);
        foreach (var members in groups.Values)
        {
            var representative = preferredDeviceId is null
                ? members[0]
                : members.FirstOrDefault(member => string.Equals(
                    member.Device.Id,
                    preferredDeviceId,
                    StringComparison.Ordinal)) ?? members[0];
            physicalDevices.Add(representative.Device);
            routedInterfaces.AddRange(members.Select(member => new RawInputKeyboardDevice(
                member.RuntimeHandle,
                representative.Device,
                member.ContainerId)));
        }

        return new GroupedRawInputKeyboards(
            routedInterfaces.AsReadOnly(),
            physicalDevices.AsReadOnly());
    }
}

internal sealed record GroupedRawInputKeyboards(
    IReadOnlyList<RawInputKeyboardDevice> Interfaces,
    IReadOnlyList<KeyboardDevice> PhysicalDevices);
