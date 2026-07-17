using System.Diagnostics.CodeAnalysis;

namespace KeyDeckStudio.Windows.Input;

internal sealed class RawInputDeviceHandleMap
{
    private readonly object _gate = new();
    private readonly HashSet<nint> _removedHandles = [];
    private IReadOnlyDictionary<nint, string> _snapshot = new Dictionary<nint, string>();
    private long _version;

    internal bool TryGetDeviceId(nint handle, [NotNullWhen(true)] out string? deviceId) =>
        Volatile.Read(ref _snapshot).TryGetValue(handle, out deviceId);

    internal bool MarkArrived(nint handle, [NotNullWhen(true)] out string? previousDeviceId)
    {
        lock (_gate)
        {
            _removedHandles.Remove(handle);
            _version++;
            var current = Volatile.Read(ref _snapshot);
            var found = current.TryGetValue(handle, out previousDeviceId);
            if (found)
            {
                // Fail closed even if Windows omitted or reordered a removal message:
                // a reused connection handle is unresolved until fresh enumeration.
                var next = new Dictionary<nint, string>(current);
                next.Remove(handle);
                Volatile.Write(ref _snapshot, next);
            }

            return found;
        }
    }

    internal bool MarkRemoved(nint handle, [NotNullWhen(true)] out string? deviceId)
    {
        lock (_gate)
        {
            _removedHandles.Add(handle);
            _version++;
            var current = Volatile.Read(ref _snapshot);
            var found = current.TryGetValue(handle, out deviceId);
            if (found)
            {
                var next = new Dictionary<nint, string>(current);
                next.Remove(handle);
                Volatile.Write(ref _snapshot, next);
            }

            return found;
        }
    }

    internal long CaptureVersion()
    {
        lock (_gate)
        {
            return _version;
        }
    }

    internal bool TryReplace(IReadOnlyList<RawInputKeyboardDevice> devices, long expectedVersion)
    {
        lock (_gate)
        {
            if (_version != expectedVersion)
            {
                return false;
            }

            var next = new Dictionary<nint, string>(devices.Count);
            var enumeratedHandles = new HashSet<nint>();
            foreach (var device in devices)
            {
                enumeratedHandles.Add(device.RuntimeHandle);
                if (!_removedHandles.Contains(device.RuntimeHandle))
                {
                    next[device.RuntimeHandle] = device.Device.Id;
                }
            }

            // A removal tombstone is retained only while a stale enumeration still
            // reports that handle. A later GIDC_ARRIVAL explicitly releases it sooner.
            _removedHandles.RemoveWhere(handle => !enumeratedHandles.Contains(handle));
            Volatile.Write(ref _snapshot, next);
            return true;
        }
    }

    internal void Clear()
    {
        lock (_gate)
        {
            _removedHandles.Clear();
            _version++;
            Volatile.Write(ref _snapshot, new Dictionary<nint, string>());
        }
    }
}
