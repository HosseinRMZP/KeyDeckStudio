using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationAttemptPreparerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactEntropyBuildsAndAtomicallyStoresTheCompleteAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var entropy = ExactEntropy();
        var preparer = Preparer(store, entropy);

        using var result = Assert.IsType<CommunityGoogleAuthorizationPreparationResult>(
            preparer.Prepare(Request()));
        var query = ParseQuery(result.AuthorizationUri);
        var state = Encode(0x11, 32);
        var nonce = Encode(0x22, 32);
        var verifier = Encode(0x33, 32);
        var correlation = Encode(0x44, 32);

        Assert.Equal(6, entropy.FillCount);
        Assert.Equal(Now, result.CookieDescriptor.CreatedAt);
        Assert.Equal(
            Now.Add(CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime),
            result.CookieDescriptor.ExpiresAt);
        CommunityGoogleCallbackCookiePolicy.Validate(result.CookieDescriptor);
        Assert.Equal(state, query["state"]);
        Assert.Equal(nonce, query["nonce"]);
        Assert.Equal(
            Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            query["code_challenge"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.DoesNotContain(verifier, result.AuthorizationUri.AbsoluteUri, StringComparison.Ordinal);
        Assert.DoesNotContain(correlation, result.AuthorizationUri.AbsoluteUri, StringComparison.Ordinal);

        var copiedCorrelation = Copy(result.CallbackCorrelationReference);
        Assert.Equal(correlation, Encoding.ASCII.GetString(copiedCorrelation));
        var resolved = await store.ResolveAsync(
            result.CallbackCorrelationReference,
            Now,
            TestContext.Current.CancellationToken);
        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.Resolved, resolved.Status);

        var consumed = await store.TryConsumeAsync(
            new ProviderAuthorizationAttemptConsumeRequest(
                IdentityContractValidator.CurrentVersion,
                resolved.AuthorizationAttemptId!.Value,
                Hash(state),
                Now.AddMinutes(1)),
            TestContext.Current.CancellationToken);
        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.Consumed, consumed.Status);
        Assert.Equal(Hash(nonce), consumed.ConsumedState!.NonceHash);
        Assert.Equal(Request().DesktopRedirectUri, consumed.ConsumedState.DesktopRedirectUri);
        Assert.Equal(Request().DesktopPkceChallenge, consumed.ConsumedState.DesktopPkceChallenge);
        Assert.Equal(Now, consumed.ConsumedState.CreatedAt);
        Assert.Equal(
            Now.Add(CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime),
            consumed.ConsumedState.ExpiresAt);

        using var taken = store.TryTakeProviderVerifier(
            consumed.ConsumedState.ProviderSecretLease,
            Now.AddMinutes(1)).Secret;
        Assert.NotNull(taken);
        var copiedVerifier = Copy(taken!);
        Assert.Equal(verifier, Encoding.ASCII.GetString(copiedVerifier));
        CryptographicOperations.ZeroMemory(copiedVerifier);
        CryptographicOperations.ZeroMemory(copiedCorrelation);
    }

    [Fact]
    public void ResultOwnsAndClearsItsBrowserCorrelationReference()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var result = Assert.IsType<CommunityGoogleAuthorizationPreparationResult>(
            Preparer(store, ExactEntropy()).Prepare(Request()));
        var reference = result.CallbackCorrelationReference;
        var diagnostic = result.ToString();

        Assert.DoesNotContain(
            result.AuthorizationUri.AbsoluteUri,
            diagnostic,
            StringComparison.Ordinal);
        Assert.DoesNotContain(Encode(0x44, 32), diagnostic, StringComparison.Ordinal);

        result.Dispose();

        Assert.True(reference.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => result.CallbackCorrelationReference);
        Assert.Contains("Disposed", result.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(InvalidRequest.PublicOrigin)]
    [InlineData(InvalidRequest.ClientId)]
    [InlineData(InvalidRequest.DesktopRedirect)]
    [InlineData(InvalidRequest.DesktopChallenge)]
    public void InvalidPublicInputFailsWithoutStoredState(InvalidRequest invalid)
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var valid = Request();
        var request = invalid switch
        {
            InvalidRequest.PublicOrigin =>
                valid with { PublicOrigin = new Uri("http://identity.keydeck.example/") },
            InvalidRequest.ClientId => valid with { ClientId = "not-google" },
            InvalidRequest.DesktopRedirect =>
                valid with { DesktopRedirectUri = new Uri("https://example.com/callback") },
            InvalidRequest.DesktopChallenge => valid with
            {
                DesktopPkceChallenge = new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    PkceChallengeMethod.S256,
                    "short"),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid)),
        };

        var result = Preparer(store, ExactEntropy()).Prepare(request);

        Assert.Null(result);
        Assert.Contains("Count = 0", store.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ReusedProofEntropyFailsClosedWithoutPartialInsertion()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var repeated = Enumerable.Repeat((byte)0x77, 32).ToArray();
        var entropy = new SequenceEntropySource(
            Enumerable.Repeat((byte)0x01, 16).ToArray(),
            Enumerable.Repeat((byte)0x02, 16).ToArray(),
            repeated,
            repeated,
            Enumerable.Repeat((byte)0x33, 32).ToArray(),
            Enumerable.Repeat((byte)0x44, 32).ToArray());

        var result = Preparer(store, entropy).Prepare(Request());

        Assert.Null(result);
        Assert.Contains("Count = 0", store.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void EntropyFailureReturnsNoAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var preparer = Preparer(store, new ThrowingEntropySource());

        var result = preparer.Prepare(Request());

        Assert.Null(result);
        Assert.Contains("Count = 0", store.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NonUtcClockFailsWithoutStoredState()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var preparer = new CommunityGoogleAuthorizationAttemptPreparer(
            store,
            new FixedTimeProvider(Now.ToOffset(TimeSpan.FromHours(3))),
            ExactEntropy());

        var result = preparer.Prepare(Request());

        Assert.Null(result);
        Assert.Contains("Count = 0", store.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateGeneratedIdentifiersDoNotReplaceTheExistingAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        using var first = Assert.IsType<CommunityGoogleAuthorizationPreparationResult>(
            Preparer(store, ExactEntropy()).Prepare(Request()));
        var second = Preparer(store, ExactEntropy()).Prepare(Request());

        Assert.Null(second);
        Assert.Contains("Count = 1", store.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void DisposedStoreRejectsPreparation()
    {
        var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        store.Dispose();

        Assert.Throws<ObjectDisposedException>(
            () => Preparer(store, ExactEntropy()).Prepare(Request()));
    }

    private static CommunityGoogleAuthorizationAttemptPreparer Preparer(
        CommunityInMemoryProviderAuthorizationAttemptStore store,
        ICommunityGoogleAuthorizationEntropySource entropy) =>
        new(store, new FixedTimeProvider(Now), entropy);

    private static CommunityGoogleAuthorizationPreparationRequest Request() =>
        new(
            new Uri("https://identity.keydeck.example/"),
            "1234567890-preparation.apps.googleusercontent.com",
            new Uri("http://127.0.0.1:49152/callback/preparation"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(0x55, 32)));

    private static SequenceEntropySource ExactEntropy() =>
        new(
            Enumerable.Repeat((byte)0x01, 16).ToArray(),
            Enumerable.Repeat((byte)0x02, 16).ToArray(),
            Enumerable.Repeat((byte)0x11, 32).ToArray(),
            Enumerable.Repeat((byte)0x22, 32).ToArray(),
            Enumerable.Repeat((byte)0x33, 32).ToArray(),
            Enumerable.Repeat((byte)0x44, 32).ToArray());

    private static Dictionary<string, string> ParseQuery(Uri uri) =>
        uri.Query[1..]
            .Split('&')
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => Uri.UnescapeDataString(pair[1]),
                StringComparer.Ordinal);

    private static byte[] Copy(ProtectedConfigurationSecret secret)
    {
        var bytes = new byte[secret.Length];
        secret.CopyTo(bytes);
        return bytes;
    }

    private static string Hash(string value) =>
        Encode(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    private static string Encode(byte value, int count) =>
        Encode(Enumerable.Repeat(value, count).ToArray());

    private static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class SequenceEntropySource(params byte[][] values) :
        ICommunityGoogleAuthorizationEntropySource
    {
        private int index;

        internal int FillCount => index;

        public void Fill(Span<byte> destination)
        {
            var value = values[index++];
            Assert.Equal(destination.Length, value.Length);
            value.CopyTo(destination);
        }
    }

    private sealed class ThrowingEntropySource :
        ICommunityGoogleAuthorizationEntropySource
    {
        public void Fill(Span<byte> destination) =>
            throw new InvalidOperationException("Injected entropy failure.");
    }

    public enum InvalidRequest
    {
        PublicOrigin,
        ClientId,
        DesktopRedirect,
        DesktopChallenge,
    }
}
