using System.Security.Cryptography;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed non-sensitive result of importing an ES256 signing key.</summary>
public enum CommunityEs256SigningKeyBuildFailure
{
    /// <summary>The key was imported.</summary>
    None = 0,
    /// <summary>The protected payload was unavailable or invalid.</summary>
    InvalidPayload = 1,
}

/// <summary>Owned result containing no exportable key material.</summary>
public sealed record CommunityEs256SigningKeyBuildResult(
    bool IsValid,
    CommunityEs256SigningKeyBuildFailure Failure,
    CommunityEs256SigningKeyHandle? Handle)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityEs256SigningKeyBuildResult)} {{ IsValid = {IsValid}, " +
        $"Failure = {Failure}, Handle = {(Handle is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>An owned non-exporting ES256 signer over one validated P-256 key.</summary>
public sealed class CommunityEs256SigningKeyHandle : IDisposable
{
    /// <summary>The exact JOSE ES256 signature length.</summary>
    public const int SignatureSizeBytes = 64;

    /// <summary>The largest accepted JWS signing input.</summary>
    public const int MaximumSigningInputBytes = 16 * 1024;

    private readonly object sync = new();
    private ECDsa? key;

    private CommunityEs256SigningKeyHandle(ECDsa key)
    {
        this.key = key;
    }

    /// <summary>Gets whether the owned private key has been released.</summary>
    public bool IsDisposed
    {
        get
        {
            lock (sync)
            {
                return key is null;
            }
        }
    }

    /// <summary>Imports an exact validated PKCS#8 P-256 private key.</summary>
    public static CommunityEs256SigningKeyBuildResult Create(
        ProtectedConfigurationSecret secret)
    {
        if (!CommunityEs256KeyImporter.TryImport(secret, out var key))
        {
            return new CommunityEs256SigningKeyBuildResult(
                false,
                CommunityEs256SigningKeyBuildFailure.InvalidPayload,
                null);
        }

        return new CommunityEs256SigningKeyBuildResult(
            true,
            CommunityEs256SigningKeyBuildFailure.None,
            new CommunityEs256SigningKeyHandle(key));
    }

    /// <summary>
    /// Writes one fixed-width IEEE P1363 ECDSA-SHA256 signature.
    /// </summary>
    public int Sign(
        ReadOnlySpan<byte> signingInput,
        Span<byte> destination)
    {
        if (signingInput.Length is < 1 or > MaximumSigningInputBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(signingInput));
        }

        if (destination.Length < SignatureSizeBytes)
        {
            throw new ArgumentException(
                "Destination must hold one ES256 signature.",
                nameof(destination));
        }

        lock (sync)
        {
            var current = key ??
                throw new ObjectDisposedException(nameof(CommunityEs256SigningKeyHandle));
            if (!current.TrySignData(
                    signingInput,
                    destination,
                    HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation,
                    out var bytesWritten) ||
                bytesWritten != SignatureSizeBytes)
            {
                throw new CryptographicException("ES256 signing failed.");
            }

            return bytesWritten;
        }
    }

    /// <summary>Verifies one exact fixed-width ES256 signature.</summary>
    public bool Verify(
        ReadOnlySpan<byte> signingInput,
        ReadOnlySpan<byte> signature)
    {
        if (signingInput.Length is < 1 or > MaximumSigningInputBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(signingInput));
        }

        if (signature.Length != SignatureSizeBytes)
        {
            return false;
        }

        lock (sync)
        {
            var current = key ??
                throw new ObjectDisposedException(nameof(CommunityEs256SigningKeyHandle));
            return current.VerifyData(
                signingInput,
                signature,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ECDsa? owned;
        lock (sync)
        {
            owned = key;
            key = null;
        }

        owned?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityEs256SigningKeyHandle)} {{ Algorithm = ES256, " +
        $"State = {(IsDisposed ? "Disposed" : "Available")} }}";
}
