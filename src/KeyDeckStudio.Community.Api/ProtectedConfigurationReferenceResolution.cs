using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>An owned bounded secret buffer that clears its private copy when disposed.</summary>
public sealed class ProtectedConfigurationSecret : IDisposable
{
    private const int MaximumLength = 4096;
    private byte[]? bytes;

    private ProtectedConfigurationSecret(ReadOnlySpan<byte> value)
    {
        if (value.Length is < 1 or > MaximumLength)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        bytes = value.ToArray();
    }

    /// <summary>Gets the bounded secret length, or zero after disposal.</summary>
    public int Length => Volatile.Read(ref bytes)?.Length ?? 0;

    /// <summary>Gets whether this owned buffer has been cleared and released.</summary>
    public bool IsDisposed => Volatile.Read(ref bytes) is null;

    /// <summary>Creates an owned copy of bounded secret bytes.</summary>
    /// <param name="value">The untrusted bytes to copy.</param>
    /// <returns>An owned disposable secret buffer.</returns>
    public static ProtectedConfigurationSecret Create(ReadOnlySpan<byte> value) => new(value);

    /// <summary>Copies the secret into caller-owned memory without exposing the internal buffer.</summary>
    /// <param name="destination">A destination at least <see cref="Length"/> bytes long.</param>
    public void CopyTo(Span<byte> destination)
    {
        var current = Volatile.Read(ref bytes) ??
            throw new ObjectDisposedException(nameof(ProtectedConfigurationSecret));
        if (destination.Length < current.Length)
        {
            throw new ArgumentException("Destination is too small.", nameof(destination));
        }

        current.CopyTo(destination);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Clear();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ProtectedConfigurationSecret)} {{ Length = [REDACTED], State = " +
        $"{(IsDisposed ? "Disposed" : "Available")} }}";

    ~ProtectedConfigurationSecret()
    {
        Clear();
    }

    private void Clear()
    {
        var owned = Interlocked.Exchange(ref bytes, null);
        if (owned is not null)
        {
            CryptographicOperations.ZeroMemory(owned);
        }
    }
}

/// <summary>Resolves one opaque protected reference without accepting a raw secret in configuration.</summary>
public interface IProtectedConfigurationReferenceResolver
{
    /// <summary>Returns one owned secret buffer, or null when the reference is unavailable.</summary>
    /// <param name="reference">The validated opaque reference.</param>
    /// <param name="cancellationToken">Cancellation for the external resolution operation.</param>
    ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
        ProtectedConfigurationReference reference,
        CancellationToken cancellationToken);
}

/// <summary>Production-safe resolver that never returns a secret.</summary>
public sealed class UnavailableProtectedConfigurationReferenceResolver :
    IProtectedConfigurationReferenceResolver
{
    private UnavailableProtectedConfigurationReferenceResolver()
    {
    }

    /// <summary>Gets the stateless unavailable resolver.</summary>
    public static UnavailableProtectedConfigurationReferenceResolver Instance { get; } = new();

    /// <inheritdoc />
    public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
        ProtectedConfigurationReference reference,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<ProtectedConfigurationSecret?>(null);
    }
}

/// <summary>Applies a hard timeout and closed failure mapping to protected-reference resolution.</summary>
public static class BoundedProtectedConfigurationReferenceResolver
{
    /// <summary>The longest permitted external resolution attempt.</summary>
    public static TimeSpan MaximumTimeout { get; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Resolves one validated reference. Timeout, resolver failure and invalid output return unavailable.
    /// </summary>
    /// <param name="resolver">The untrusted external resolver adapter.</param>
    /// <param name="reference">The opaque protected reference.</param>
    /// <param name="timeout">A positive timeout no longer than five seconds.</param>
    /// <param name="cancellationToken">Caller cancellation, which always propagates.</param>
    /// <returns>An owned secret buffer, or null when resolution fails closed.</returns>
    public static async ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference reference,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(reference);
        if (timeout <= TimeSpan.Zero || timeout > MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        ValidateReference(reference);
        cancellationToken.ThrowIfCancellationRequested();
        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        var pending = resolver.ResolveAsync(reference, timeoutCancellation.Token).AsTask();
        try
        {
            var secret = await pending.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
            if (secret is null || !secret.IsDisposed)
            {
                return secret;
            }

            secret.Dispose();
            return null;
        }
        catch (TimeoutException)
        {
            timeoutCancellation.Cancel();
            _ = DisposeLateResultAsync(pending);
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            timeoutCancellation.Cancel();
            _ = DisposeLateResultAsync(pending);
            throw;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void ValidateReference(ProtectedConfigurationReference reference)
    {
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = reference,
            });
    }

    private static async Task DisposeLateResultAsync(
        Task<ProtectedConfigurationSecret?> pending)
    {
        try
        {
            var secret = await pending.ConfigureAwait(false);
            secret?.Dispose();
        }
        catch (Exception)
        {
            // The public result is already closed; observing the late failure prevents escalation.
        }
    }
}
