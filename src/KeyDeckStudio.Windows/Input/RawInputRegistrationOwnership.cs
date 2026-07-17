namespace KeyDeckStudio.Windows.Input;

internal static class RawInputRegistrationOwnership
{
    private static readonly object Gate = new();
    private static object? _owner;

    internal static void Acquire(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        lock (Gate)
        {
            if (_owner is not null && !ReferenceEquals(_owner, owner))
            {
                throw new InvalidOperationException(
                    "Only one Raw Input keyboard source can be active in a process.");
            }

            _owner = owner;
        }
    }

    internal static void Release(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        lock (Gate)
        {
            if (ReferenceEquals(_owner, owner))
            {
                _owner = null;
            }
        }
    }
}
