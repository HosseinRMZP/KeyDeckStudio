using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Validated public inputs for one future Google authorization start.</summary>
internal sealed record CommunityGoogleAuthorizationPreparationRequest(
    Uri PublicOrigin,
    string ClientId,
    Uri DesktopRedirectUri,
    PkceChallenge DesktopPkceChallenge)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationPreparationRequest)} {{ " +
        $"PublicOrigin = [REDACTED], ClientId = [REDACTED], " +
        $"DesktopRedirectUri = [REDACTED], DesktopPkceChallenge = [REDACTED] }}";
}

/// <summary>
/// Owned preparation result. The future host must dispose the browser reference.
/// </summary>
internal sealed class CommunityGoogleAuthorizationPreparationResult : IDisposable
{
    private ProtectedConfigurationSecret? callbackCorrelationReference;

    internal CommunityGoogleAuthorizationPreparationResult(
        Uri authorizationUri,
        ProtectedConfigurationSecret callbackCorrelationReference,
        CommunityGoogleCallbackCookieDescriptor cookieDescriptor)
    {
        AuthorizationUri = authorizationUri;
        this.callbackCorrelationReference = callbackCorrelationReference;
        CookieDescriptor = cookieDescriptor;
    }

    internal Uri AuthorizationUri { get; }

    internal CommunityGoogleCallbackCookieDescriptor CookieDescriptor { get; }

    internal ProtectedConfigurationSecret CallbackCorrelationReference =>
        Volatile.Read(ref callbackCorrelationReference) ??
        throw new ObjectDisposedException(
            nameof(CommunityGoogleAuthorizationPreparationResult));

    public void Dispose()
    {
        Interlocked.Exchange(ref callbackCorrelationReference, null)?.Dispose();
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthorizationPreparationResult)} {{ " +
        $"AuthorizationUri = [REDACTED], CallbackCorrelationReference = " +
        $"{(Volatile.Read(ref callbackCorrelationReference) is null ? "Disposed" : "[REDACTED]")} }}";
}

/// <summary>Fills caller-owned buffers with independent cryptographic entropy.</summary>
internal interface ICommunityGoogleAuthorizationEntropySource
{
    void Fill(Span<byte> destination);
}

internal sealed class CommunityGoogleAuthorizationEntropySource :
    ICommunityGoogleAuthorizationEntropySource
{
    private CommunityGoogleAuthorizationEntropySource()
    {
    }

    internal static CommunityGoogleAuthorizationEntropySource Instance { get; } = new();

    public void Fill(Span<byte> destination) =>
        RandomNumberGenerator.Fill(destination);
}

/// <summary>
/// Creates and atomically stores one complete unregistered Google authorization attempt.
/// </summary>
internal sealed class CommunityGoogleAuthorizationAttemptPreparer
{
    internal static readonly TimeSpan AttemptLifetime = TimeSpan.FromMinutes(5);

    private const int RandomLength = 32;
    private const int EncodedLength = 43;
    private readonly CommunityInMemoryProviderAuthorizationAttemptStore attemptStore;
    private readonly TimeProvider timeProvider;
    private readonly ICommunityGoogleAuthorizationEntropySource entropySource;

    internal CommunityGoogleAuthorizationAttemptPreparer(
        CommunityInMemoryProviderAuthorizationAttemptStore attemptStore,
        TimeProvider timeProvider,
        ICommunityGoogleAuthorizationEntropySource entropySource)
    {
        ArgumentNullException.ThrowIfNull(attemptStore);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(entropySource);
        this.attemptStore = attemptStore;
        this.timeProvider = timeProvider;
        this.entropySource = entropySource;
    }

    internal CommunityGoogleAuthorizationPreparationResult? Prepare(
        CommunityGoogleAuthorizationPreparationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Span<byte> attemptIdBytes = stackalloc byte[16];
        Span<byte> leaseIdBytes = stackalloc byte[16];
        Span<byte> stateRandom = stackalloc byte[RandomLength];
        Span<byte> nonceRandom = stackalloc byte[RandomLength];
        Span<byte> verifierRandom = stackalloc byte[RandomLength];
        Span<byte> correlationRandom = stackalloc byte[RandomLength];
        Span<byte> state = stackalloc byte[EncodedLength];
        Span<byte> nonce = stackalloc byte[EncodedLength];
        Span<byte> verifier = stackalloc byte[EncodedLength];
        Span<byte> correlation = stackalloc byte[EncodedLength];
        Span<byte> hash = stackalloc byte[RandomLength];
        ProtectedConfigurationSecret? correlationSecret = null;
        try
        {
            entropySource.Fill(attemptIdBytes);
            entropySource.Fill(leaseIdBytes);
            entropySource.Fill(stateRandom);
            entropySource.Fill(nonceRandom);
            entropySource.Fill(verifierRandom);
            entropySource.Fill(correlationRandom);
            if (!AllIndependent(
                    attemptIdBytes,
                    leaseIdBytes,
                    stateRandom,
                    nonceRandom,
                    verifierRandom,
                    correlationRandom))
            {
                return null;
            }

            var attemptId = new Guid(attemptIdBytes);
            var leaseId = new Guid(leaseIdBytes);
            if (attemptId == Guid.Empty || leaseId == Guid.Empty)
            {
                return null;
            }

            Encode(stateRandom, state);
            Encode(nonceRandom, nonce);
            Encode(verifierRandom, verifier);
            Encode(correlationRandom, correlation);
            SHA256.HashData(verifier, hash);
            var providerChallenge = EncodeRandomToString(hash);
            var stateText = AsciiString(state);
            var nonceText = AsciiString(nonce);
            var createdAt = timeProvider.GetUtcNow();
            if (createdAt.Offset != TimeSpan.Zero ||
                createdAt > DateTimeOffset.MaxValue - AttemptLifetime)
            {
                return null;
            }

            var expiresAt = createdAt.Add(AttemptLifetime);
            var stateHash = HashEncoded(state);
            var nonceHash = HashEncoded(nonce);
            var authorizationAttempt = new CommunityGoogleAuthorizationAttempt(
                IdentityContractValidator.CurrentVersion,
                request.PublicOrigin,
                request.ClientId,
                stateText,
                nonceText,
                new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    PkceChallengeMethod.S256,
                    providerChallenge));
            var authorizationRequest =
                CommunityGoogleAuthorizationRequestBuilder.Build(authorizationAttempt);
            if (!authorizationRequest.IsValid ||
                authorizationRequest.AuthorizationUri is null)
            {
                return null;
            }

            var cookieDescriptor = CommunityGoogleCallbackCookiePolicy.CreateWrite(
                createdAt,
                expiresAt);
            var storedState = new ProviderAuthorizationAttemptState(
                IdentityContractValidator.CurrentVersion,
                attemptId,
                ExternalAuthorizationProvider.Google,
                request.DesktopRedirectUri,
                request.DesktopPkceChallenge,
                stateHash,
                nonceHash,
                new TransientSecretLease(
                    IdentityContractValidator.CurrentVersion,
                    leaseId,
                    attemptId,
                    TransientSecretPurpose.ProviderPkceVerifier,
                    createdAt,
                    expiresAt),
                createdAt,
                expiresAt,
                null,
                1);
            correlationSecret = ProtectedConfigurationSecret.Create(correlation);
            if (!attemptStore.TryAdd(storedState, verifier, correlationSecret))
            {
                return null;
            }

            var result = new CommunityGoogleAuthorizationPreparationResult(
                authorizationRequest.AuthorizationUri,
                correlationSecret,
                cookieDescriptor);
            correlationSecret = null;
            return result;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (ObjectDisposedException)
        {
            throw;
        }
        catch
        {
            return null;
        }
        finally
        {
            correlationSecret?.Dispose();
            CryptographicOperations.ZeroMemory(attemptIdBytes);
            CryptographicOperations.ZeroMemory(leaseIdBytes);
            CryptographicOperations.ZeroMemory(stateRandom);
            CryptographicOperations.ZeroMemory(nonceRandom);
            CryptographicOperations.ZeroMemory(verifierRandom);
            CryptographicOperations.ZeroMemory(correlationRandom);
            CryptographicOperations.ZeroMemory(state);
            CryptographicOperations.ZeroMemory(nonce);
            CryptographicOperations.ZeroMemory(verifier);
            CryptographicOperations.ZeroMemory(correlation);
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    private static string HashEncoded(ReadOnlySpan<byte> value)
    {
        Span<byte> hash = stackalloc byte[RandomLength];
        try
        {
            SHA256.HashData(value, hash);
            return EncodeRandomToString(hash);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    private static string AsciiString(ReadOnlySpan<byte> value) =>
        System.Text.Encoding.ASCII.GetString(value);

    private static string EncodeRandomToString(ReadOnlySpan<byte> value)
    {
        Span<byte> encoded = stackalloc byte[EncodedLength];
        try
        {
            Encode(value, encoded);
            return AsciiString(encoded);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
        }
    }

    private static void Encode(ReadOnlySpan<byte> value, Span<byte> destination)
    {
        Span<byte> padded = stackalloc byte[44];
        try
        {
            if (Base64.EncodeToUtf8(
                    value,
                    padded,
                    out var consumed,
                    out var written) != OperationStatus.Done ||
                consumed != value.Length ||
                written != padded.Length ||
                padded[^1] != (byte)'=')
            {
                throw new CryptographicException("Could not encode authorization entropy.");
            }

            for (var index = 0; index < destination.Length; index++)
            {
                destination[index] = padded[index] switch
                {
                    (byte)'+' => (byte)'-',
                    (byte)'/' => (byte)'_',
                    var current => current,
                };
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(padded);
        }
    }

    private static bool AllIndependent(
        ReadOnlySpan<byte> attemptId,
        ReadOnlySpan<byte> leaseId,
        ReadOnlySpan<byte> state,
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> verifier,
        ReadOnlySpan<byte> correlation) =>
        !CryptographicOperations.FixedTimeEquals(attemptId, leaseId) &&
        !CryptographicOperations.FixedTimeEquals(state, nonce) &&
        !CryptographicOperations.FixedTimeEquals(state, verifier) &&
        !CryptographicOperations.FixedTimeEquals(state, correlation) &&
        !CryptographicOperations.FixedTimeEquals(nonce, verifier) &&
        !CryptographicOperations.FixedTimeEquals(nonce, correlation) &&
        !CryptographicOperations.FixedTimeEquals(verifier, correlation);
}
