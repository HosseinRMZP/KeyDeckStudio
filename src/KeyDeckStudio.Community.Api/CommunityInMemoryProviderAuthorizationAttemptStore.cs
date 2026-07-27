using System.Buffers;
using System.Buffers.Text;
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
    ICommunityGoogleCallbackCorrelationResolver,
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
        ReadOnlySpan<byte> providerPkceVerifier) =>
        TryAddCore(state, providerPkceVerifier, []);

    /// <summary>
    /// Atomically adds an attempt, verifier and hashed browser correlation reference.
    /// </summary>
    internal bool TryAdd(
        ProviderAuthorizationAttemptState state,
        ReadOnlySpan<byte> providerPkceVerifier,
        ProtectedConfigurationSecret callbackCorrelationReference)
    {
        ArgumentNullException.ThrowIfNull(callbackCorrelationReference);
        ProviderAuthorizationAttemptPolicy.Validate(state);
        ValidateVerifier(providerPkceVerifier);
        Span<byte> reference = stackalloc byte[43];
        Span<byte> correlationHash = stackalloc byte[32];
        try
        {
            if (callbackCorrelationReference.IsDisposed ||
                callbackCorrelationReference.Length != reference.Length)
            {
                return false;
            }

            callbackCorrelationReference.CopyTo(reference);
            if (!IsCanonicalReference(reference))
            {
                return false;
            }

            SHA256.HashData(reference, correlationHash);
            return TryAddCore(state, providerPkceVerifier, correlationHash);
        }
        catch (ObjectDisposedException) when (!Volatile.Read(ref disposed))
        {
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(reference);
            CryptographicOperations.ZeroMemory(correlationHash);
        }
    }

    private bool TryAddCore(
        ProviderAuthorizationAttemptState state,
        ReadOnlySpan<byte> providerPkceVerifier,
        ReadOnlySpan<byte> callbackCorrelationHash)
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
                    state.ProviderSecretLease.ReferenceId) ||
                !callbackCorrelationHash.IsEmpty &&
                ContainsCorrelationHash(callbackCorrelationHash))
            {
                return false;
            }

            var owned = bufferFactory.CreateCopy(providerPkceVerifier);
            byte[]? ownedCorrelationHash = null;
            try
            {
                ownedCorrelationHash = callbackCorrelationHash.IsEmpty
                    ? null
                    : callbackCorrelationHash.ToArray();
                if (owned.Length != providerPkceVerifier.Length ||
                    !owned.AsSpan().SequenceEqual(providerPkceVerifier))
                {
                    throw new InvalidOperationException(
                        "Transient secret buffer copy failed.");
                }

                entries.Add(
                    state.Id,
                    new Entry(state, owned, ownedCorrelationHash));
                return true;
            }
            catch
            {
                CryptographicOperations.ZeroMemory(owned);
                if (ownedCorrelationHash is not null)
                {
                    CryptographicOperations.ZeroMemory(ownedCorrelationHash);
                }

                throw;
            }
        }
    }

    /// <inheritdoc />
    public ValueTask<CommunityGoogleCallbackCorrelationResult> ResolveAsync(
        ProtectedConfigurationSecret reference,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();
        if (observedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Observed time must be represented in UTC.",
                nameof(observedAt));
        }

        lock (sync)
        {
            ThrowIfDisposed();
        }

        Span<byte> temporary = stackalloc byte[43];
        Span<byte> correlationHash = stackalloc byte[32];
        try
        {
            if (reference.IsDisposed || reference.Length != temporary.Length)
            {
                return ValueTask.FromResult(NotFoundCorrelation());
            }

            reference.CopyTo(temporary);
            if (!IsCanonicalReference(temporary))
            {
                return ValueTask.FromResult(NotFoundCorrelation());
            }

            SHA256.HashData(temporary, correlationHash);
            lock (sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryFindCorrelation(
                        correlationHash,
                        out var matchedId,
                        out var matchedEntry))
                {
                    return ValueTask.FromResult(NotFoundCorrelation());
                }

                if (observedAt >= matchedEntry!.State.ExpiresAt)
                {
                    RemoveAndClear(matchedId, matchedEntry);
                    return ValueTask.FromResult(
                        new CommunityGoogleCallbackCorrelationResult(
                            CommunityGoogleCallbackCorrelationStatus.Expired,
                            null));
                }

                return ValueTask.FromResult(
                    new CommunityGoogleCallbackCorrelationResult(
                        CommunityGoogleCallbackCorrelationStatus.Resolved,
                        matchedId));
            }
        }
        catch (ObjectDisposedException) when (!Volatile.Read(ref disposed))
        {
            return ValueTask.FromResult(NotFoundCorrelation());
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
            CryptographicOperations.ZeroMemory(correlationHash);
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
                if (entry.CallbackCorrelationHash is not null)
                {
                    CryptographicOperations.ZeroMemory(entry.CallbackCorrelationHash);
                }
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

    private static bool IsCanonicalReference(ReadOnlySpan<byte> value)
    {
        if (value.Length != 43)
        {
            return false;
        }

        Span<byte> padded = stackalloc byte[44];
        Span<byte> decoded = stackalloc byte[32];
        Span<byte> canonical = stackalloc byte[44];
        try
        {
            value.CopyTo(padded);
            for (var index = 0; index < value.Length; index++)
            {
                padded[index] = padded[index] switch
                {
                    (byte)'-' => (byte)'+',
                    (byte)'_' => (byte)'/',
                    var current => current,
                };
            }

            padded[^1] = (byte)'=';
            if (Base64.DecodeFromUtf8(
                    padded,
                    decoded,
                    out var consumed,
                    out var written) != OperationStatus.Done ||
                consumed != padded.Length ||
                written != decoded.Length ||
                Base64.EncodeToUtf8(
                    decoded,
                    canonical,
                    out var encodedConsumed,
                    out var encodedWritten) != OperationStatus.Done ||
                encodedConsumed != decoded.Length ||
                encodedWritten != canonical.Length)
            {
                return false;
            }

            for (var index = 0; index < value.Length; index++)
            {
                canonical[index] = canonical[index] switch
                {
                    (byte)'+' => (byte)'-',
                    (byte)'/' => (byte)'_',
                    var current => current,
                };
            }

            return canonical[^1] == (byte)'=' &&
                CryptographicOperations.FixedTimeEquals(
                    canonical[..^1],
                    value);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(padded);
            CryptographicOperations.ZeroMemory(decoded);
            CryptographicOperations.ZeroMemory(canonical);
        }
    }

    private bool ContainsCorrelationHash(ReadOnlySpan<byte> value)
    {
        foreach (var entry in entries.Values)
        {
            if (entry.CallbackCorrelationHash is not null &&
                CryptographicOperations.FixedTimeEquals(
                    entry.CallbackCorrelationHash,
                    value))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryFindCorrelation(
        ReadOnlySpan<byte> value,
        out Guid id,
        out Entry? entry)
    {
        foreach (var pair in entries)
        {
            if (pair.Value.CallbackCorrelationHash is not null &&
                CryptographicOperations.FixedTimeEquals(
                    pair.Value.CallbackCorrelationHash,
                    value))
            {
                id = pair.Key;
                entry = pair.Value;
                return true;
            }
        }

        id = Guid.Empty;
        entry = null;
        return false;
    }

    private void RemoveAndClear(Guid id, Entry entry)
    {
        entries.Remove(id);
        CryptographicOperations.ZeroMemory(entry.ProviderPkceVerifier);
        if (entry.CallbackCorrelationHash is not null)
        {
            CryptographicOperations.ZeroMemory(entry.CallbackCorrelationHash);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private sealed class Entry(
        ProviderAuthorizationAttemptState state,
        byte[] providerPkceVerifier,
        byte[]? callbackCorrelationHash)
    {
        internal ProviderAuthorizationAttemptState State { get; set; } = state;

        internal byte[] ProviderPkceVerifier { get; } = providerPkceVerifier;

        internal byte[]? CallbackCorrelationHash { get; } = callbackCorrelationHash;
    }

    private static CommunityGoogleCallbackCorrelationResult NotFoundCorrelation() =>
        new(CommunityGoogleCallbackCorrelationStatus.NotFound, null);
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
