using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal enum CommunityRefreshHashKeyBuildFailure
{
    None = 0,
    InvalidPayload = 1,
}

internal sealed record CommunityRefreshHashKeyBuildResult(
    bool IsValid,
    CommunityRefreshHashKeyBuildFailure Failure,
    CommunityRefreshTokenHashKeyHandle? Handle);

/// <summary>Non-exporting owned HMAC-SHA256 refresh-token hash key.</summary>
internal sealed class CommunityRefreshTokenHashKeyHandle : IDisposable
{
    internal const int KeySizeBytes = 32;
    internal const int HashSizeBytes = 32;

    private readonly Lock sync = new();
    private byte[]? key;

    private CommunityRefreshTokenHashKeyHandle(byte[] key)
    {
        this.key = key;
    }

    internal bool IsDisposed
    {
        get
        {
            lock (sync)
            {
                return key is null;
            }
        }
    }

    internal static CommunityRefreshHashKeyBuildResult Create(
        ProtectedConfigurationSecret secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.IsDisposed || secret.Length != KeySizeBytes)
        {
            return Invalid();
        }

        var temporary = new byte[KeySizeBytes];
        try
        {
            secret.CopyTo(temporary);
            return new(
                true,
                CommunityRefreshHashKeyBuildFailure.None,
                new CommunityRefreshTokenHashKeyHandle(temporary.ToArray()));
        }
        catch
        {
            return Invalid();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    internal bool TryHash(
        ReadOnlySpan<byte> credential,
        Span<byte> destination)
    {
        if (credential.Length != CommunityRefreshCredentialLeaseFactory.CredentialSizeBytes ||
            destination.Length < HashSizeBytes)
        {
            return false;
        }

        lock (sync)
        {
            if (key is null)
            {
                return false;
            }

            return HMACSHA256.TryHashData(
                key,
                credential,
                destination,
                out var written) &&
                written == HashSizeBytes;
        }
    }

    public void Dispose()
    {
        Clear();
        GC.SuppressFinalize(this);
    }

    ~CommunityRefreshTokenHashKeyHandle()
    {
        Clear();
    }

    private void Clear()
    {
        byte[]? owned;
        lock (sync)
        {
            owned = key;
            key = null;
        }

        if (owned is not null)
        {
            CryptographicOperations.ZeroMemory(owned);
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityRefreshTokenHashKeyHandle)} {{ Algorithm = HMAC-SHA256, " +
        $"Key = [REDACTED], State = {(IsDisposed ? "Disposed" : "Available")} }}";

    private static CommunityRefreshHashKeyBuildResult Invalid() =>
        new(false, CommunityRefreshHashKeyBuildFailure.InvalidPayload, null);
}

/// <summary>
/// Unregistered CSPRNG refresh credential and pre-hashed session-material
/// factory.
/// </summary>
internal sealed class CommunityRefreshCredentialLeaseFactory(
    CommunityRefreshTokenHashKeyHandle hashKey) :
    IAuthenticatedSessionBootstrapLeaseFactory
{
    internal const int CredentialSizeBytes = 48;
    private const int MaximumIdAttempts = 4;
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(29);

    public ValueTask<IAuthenticatedSessionBootstrapLease?> CreateAsync(
        Guid userAccountId,
        DateTimeOffset authenticatedAt,
        CancellationToken cancellationToken)
    {
        if (userAccountId == Guid.Empty)
        {
            throw new ArgumentException(
                "Opaque account ID cannot be empty.",
                nameof(userAccountId));
        }

        if (authenticatedAt.Offset != TimeSpan.Zero ||
            authenticatedAt > DateTimeOffset.MaxValue.Subtract(SessionLifetime))
        {
            throw new ArgumentException(
                "Authentication time must be a safe UTC instant.",
                nameof(authenticatedAt));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var credential = new byte[CredentialSizeBytes];
        var hash = new byte[CommunityRefreshTokenHashKeyHandle.HashSizeBytes];
        try
        {
            RandomNumberGenerator.Fill(credential);
            if (!hashKey.TryHash(credential, hash) ||
                !TryCreateIndependentIds(
                    out var sessionId,
                    out var familyId,
                    out var recordId))
            {
                return ValueTask.FromResult<IAuthenticatedSessionBootstrapLease?>(null);
            }

            var material = new AuthenticatedSessionBootstrapMaterial(
                IdentityContractValidator.CurrentVersion,
                sessionId,
                familyId,
                recordId,
                Convert.ToHexString(hash),
                authenticatedAt.Add(SessionLifetime),
                authenticatedAt.Add(RefreshLifetime));
            var lease = new Lease(material, credential);
            credential = [];
            return ValueTask.FromResult<IAuthenticatedSessionBootstrapLease?>(lease);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(credential);
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    private static bool TryCreateIndependentIds(
        out Guid sessionId,
        out Guid familyId,
        out Guid recordId)
    {
        for (var attempt = 0; attempt < MaximumIdAttempts; attempt++)
        {
            sessionId = CreateId();
            familyId = CreateId();
            recordId = CreateId();
            if (sessionId != Guid.Empty &&
                familyId != Guid.Empty &&
                recordId != Guid.Empty &&
                sessionId != familyId &&
                sessionId != recordId &&
                familyId != recordId)
            {
                return true;
            }
        }

        sessionId = Guid.Empty;
        familyId = Guid.Empty;
        recordId = Guid.Empty;
        return false;
    }

    private static Guid CreateId()
    {
        Span<byte> bytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(bytes);
        return new Guid(bytes);
    }

    private sealed class Lease(
        AuthenticatedSessionBootstrapMaterial material,
        byte[] credential) : IAuthenticatedSessionBootstrapLease
    {
        private readonly OwnedCredential ownedCredential = new(credential);
        private int committed;

        public AuthenticatedSessionBootstrapMaterial Material { get; } = material;
        public IAuthenticatedSessionRefreshCredential Credential => ownedCredential;

        public void Commit() => Interlocked.Exchange(ref committed, 1);

        public ValueTask DisposeAsync()
        {
            ownedCredential.Dispose();
            return ValueTask.CompletedTask;
        }

        public override string ToString() =>
            $"{nameof(Lease)} {{ Material = [REDACTED], Credential = [REDACTED], " +
            $"Committed = {Volatile.Read(ref committed) != 0} }}";
    }

    private sealed class OwnedCredential(byte[] source) :
        IAuthenticatedSessionRefreshCredential
    {
        private byte[]? bytes = source;

        public int Length => Volatile.Read(ref bytes)?.Length ?? 0;

        public void CopyTo(Span<byte> destination)
        {
            var current = Volatile.Read(ref bytes) ??
                throw new ObjectDisposedException(nameof(OwnedCredential));
            if (destination.Length < current.Length)
            {
                throw new ArgumentException(
                    "Destination is too small.",
                    nameof(destination));
            }

            current.CopyTo(destination);
        }

        public void Dispose()
        {
            Clear();
            GC.SuppressFinalize(this);
        }

        ~OwnedCredential()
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
}
