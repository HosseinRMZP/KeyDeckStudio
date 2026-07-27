using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed outcomes for taking an owned provider secret.</summary>
internal enum CommunityTransientSecretTakeStatus
{
    Taken = 0,
    NotFound = 1,
    AttemptNotConsumed = 2,
    Expired = 3,
    DestinationTooSmall = 4,
}

/// <summary>Owned transient-secret take result; the caller disposes a returned secret.</summary>
internal sealed record CommunityTransientSecretTakeResult(
    CommunityTransientSecretTakeStatus Status,
    ProtectedConfigurationSecret? Secret)
{
    public override string ToString() =>
        $"{nameof(CommunityTransientSecretTakeResult)} {{ Status = {Status}, " +
        $"Secret = {(Secret is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>Consumes one attempt-owned provider verifier exactly once.</summary>
internal interface ICommunityProviderPkceVerifierConsumer
{
    CommunityTransientSecretTakeResult TryTakeProviderVerifier(
        TransientSecretLease lease,
        DateTimeOffset observedAt);
}

/// <summary>
/// Bounded in-memory reference adapter for concurrency and secret-lifetime proof.
/// It is intentionally unregistered.
/// </summary>
internal sealed class CommunityInMemoryProviderAuthorizationAttemptStore :
    IProviderAuthorizationAttemptConsumer,
    ICommunityProviderPkceVerifierConsumer,
    IDisposable
{
    internal const int MaximumAttempts = 128;

    private readonly object sync = new();
    private readonly ICommunityTransientSecretBufferFactory bufferFactory;
    private readonly Dictionary<Guid, Entry> entries = [];
    private bool disposed;

    internal CommunityInMemoryProviderAuthorizationAttemptStore()
        : this(CommunityTransientSecretBufferFactory.Instance)
    {
    }

    internal CommunityInMemoryProviderAuthorizationAttemptStore(
        ICommunityTransientSecretBufferFactory bufferFactory)
    {
        ArgumentNullException.ThrowIfNull(bufferFactory);
        this.bufferFactory = bufferFactory;
    }

    /// <summary>Adds one validated state and copies one exact PKCE verifier.</summary>
    internal bool TryAdd(
        ProviderAuthorizationAttemptState state,
        ReadOnlySpan<byte> providerPkceVerifier)
    {
        ProviderAuthorizationAttemptPolicy.Validate(state);
        ValidateVerifier(providerPkceVerifier);

        lock (sync)
        {
            ThrowIfDisposed();
            if (entries.Count >= MaximumAttempts ||
                entries.ContainsKey(state.Id) ||
                entries.Values.Any(entry =>
                    entry.State.ProviderSecretLease.ReferenceId ==
                    state.ProviderSecretLease.ReferenceId))
            {
                return false;
            }

            var owned = bufferFactory.CreateCopy(providerPkceVerifier);
            if (owned.Length != providerPkceVerifier.Length ||
                !owned.AsSpan().SequenceEqual(providerPkceVerifier))
            {
                CryptographicOperations.ZeroMemory(owned);
                throw new InvalidOperationException("Transient secret buffer copy failed.");
            }

            try
            {
                entries.Add(state.Id, new Entry(state, owned));
                return true;
            }
            catch
            {
                CryptographicOperations.ZeroMemory(owned);
                throw;
            }
        }
    }

    /// <inheritdoc />
    public ValueTask<ProviderAuthorizationAttemptConsumeResult> TryConsumeAsync(
        ProviderAuthorizationAttemptConsumeRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            entries.TryGetValue(request.AttemptId, out var entry);
            var result = ProviderAuthorizationAttemptPolicy.Consume(entry?.State, request);
            if (result.Status == ProviderAuthorizationAttemptConsumeStatus.Consumed)
            {
                entry!.State = result.ConsumedState!;
            }
            else if (result.Status == ProviderAuthorizationAttemptConsumeStatus.Expired &&
                entry is not null)
            {
                RemoveAndClear(request.AttemptId, entry);
            }

            return ValueTask.FromResult(result);
        }
    }

    /// <summary>
    /// Copies and destroys the provider verifier after successful callback consumption.
    /// </summary>
    internal CommunityTransientSecretTakeStatus TryTakeProviderVerifier(
        TransientSecretLease lease,
        DateTimeOffset observedAt,
        Span<byte> destination,
        out int bytesWritten)
    {
        bytesWritten = 0;
        if (observedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Observed time must be represented in UTC.", nameof(observedAt));
        }

        lock (sync)
        {
            ThrowIfDisposed();
            if (!entries.TryGetValue(lease.OwnerId, out var entry) ||
                entry.State.ProviderSecretLease != lease)
            {
                return CommunityTransientSecretTakeStatus.NotFound;
            }

            if (observedAt >= entry.State.ExpiresAt)
            {
                RemoveAndClear(lease.OwnerId, entry);
                return CommunityTransientSecretTakeStatus.Expired;
            }

            if (entry.State.ConsumedAt is null)
            {
                return CommunityTransientSecretTakeStatus.AttemptNotConsumed;
            }

            if (destination.Length < entry.ProviderPkceVerifier.Length)
            {
                return CommunityTransientSecretTakeStatus.DestinationTooSmall;
            }

            entry.ProviderPkceVerifier.CopyTo(destination);
            bytesWritten = entry.ProviderPkceVerifier.Length;
            RemoveAndClear(lease.OwnerId, entry);
            return CommunityTransientSecretTakeStatus.Taken;
        }
    }

    /// <inheritdoc />
    public CommunityTransientSecretTakeResult TryTakeProviderVerifier(
        TransientSecretLease lease,
        DateTimeOffset observedAt)
    {
        Span<byte> temporary = stackalloc byte[128];
        try
        {
            var status = TryTakeProviderVerifier(
                lease,
                observedAt,
                temporary,
                out var written);
            return status == CommunityTransientSecretTakeStatus.Taken
                ? new CommunityTransientSecretTakeResult(
                    status,
                    ProtectedConfigurationSecret.Create(temporary[..written]))
                : new CommunityTransientSecretTakeResult(status, null);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    /// <summary>Removes expired attempts and clears their secret buffers.</summary>
    internal int PruneExpired(DateTimeOffset observedAt)
    {
        if (observedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Observed time must be represented in UTC.", nameof(observedAt));
        }

        lock (sync)
        {
            ThrowIfDisposed();
            var expired = entries
                .Where(pair => observedAt >= pair.Value.State.ExpiresAt)
                .Select(pair => pair.Key)
                .ToArray();
            foreach (var id in expired)
            {
                RemoveAndClear(id, entries[id]);
            }

            return expired.Length;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
            {
                return;
            }

            foreach (var entry in entries.Values)
            {
                CryptographicOperations.ZeroMemory(entry.ProviderPkceVerifier);
            }

            entries.Clear();
            disposed = true;
        }

        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        lock (sync)
        {
            return $"{nameof(CommunityInMemoryProviderAuthorizationAttemptStore)} " +
                $"{{ State = {(disposed ? "Disposed" : "Available")}, Count = {entries.Count} }}";
        }
    }

    private static void ValidateVerifier(ReadOnlySpan<byte> value)
    {
        if (value.Length is < 43 or > 128)
        {
            throw new ArgumentException(
                "Provider PKCE verifier must contain 43 to 128 ASCII characters.",
                nameof(value));
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit((char)character) &&
                character is not (byte)'-' and not (byte)'.' and not (byte)'_' and not (byte)'~')
            {
                throw new ArgumentException(
                    "Provider PKCE verifier contains a disallowed character.",
                    nameof(value));
            }
        }
    }

    private void RemoveAndClear(Guid id, Entry entry)
    {
        entries.Remove(id);
        CryptographicOperations.ZeroMemory(entry.ProviderPkceVerifier);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private sealed class Entry(
        ProviderAuthorizationAttemptState state,
        byte[] providerPkceVerifier)
    {
        internal ProviderAuthorizationAttemptState State { get; set; } = state;

        internal byte[] ProviderPkceVerifier { get; } = providerPkceVerifier;
    }
}

/// <summary>Creates an owned copy so tests can observe exact zeroization.</summary>
internal interface ICommunityTransientSecretBufferFactory
{
    byte[] CreateCopy(ReadOnlySpan<byte> value);
}

internal sealed class CommunityTransientSecretBufferFactory :
    ICommunityTransientSecretBufferFactory
{
    private CommunityTransientSecretBufferFactory()
    {
    }

    internal static CommunityTransientSecretBufferFactory Instance { get; } = new();

    public byte[] CreateCopy(ReadOnlySpan<byte> value) => value.ToArray();
}
