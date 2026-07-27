using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleJwksSnapshotCacheTests
{
    private const string ClientId =
        "1234567890-jwks-cache.apps.googleusercontent.com";
    private const string KeyId = "cache-test-key";
    private const string RawNonce =
        "QUJDREVGR0hJSktMTU5PUFFSU1RVVldYWVo3ODkwMTI";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ColdLoadThenFreshHitUsesSourceOnce()
    {
        using var rsa = RSA.Create(2048);
        var source = new SequenceSource(Success(rsa, TimeSpan.FromMinutes(5)));
        var clock = new ManualTimeProvider(Now);
        var cache = new CommunityGoogleJwksSnapshotCache(source, clock);

        var first = await cache.GetAsync(CancellationToken.None);
        clock.UtcNow = Now.AddMinutes(4);
        var second = await cache.GetAsync(CancellationToken.None);

        Assert.Equal(CommunityGoogleJwksCacheStatus.Available, first.Status);
        Assert.Same(first.Snapshot, second.Snapshot);
        Assert.Equal(1, source.CallCount);
    }

    [Fact]
    public async Task ExactExpiryRefreshesAndReplacesSnapshot()
    {
        using var firstKey = RSA.Create(2048);
        using var secondKey = RSA.Create(2048);
        var source = new SequenceSource(
            Success(firstKey, TimeSpan.FromMinutes(5)),
            Success(secondKey, TimeSpan.FromMinutes(5)));
        var clock = new ManualTimeProvider(Now);
        var cache = new CommunityGoogleJwksSnapshotCache(source, clock);

        var first = await cache.GetAsync(CancellationToken.None);
        clock.UtcNow = Now.AddMinutes(5);
        var second = await cache.GetAsync(CancellationToken.None);

        Assert.Equal(CommunityGoogleJwksCacheStatus.Available, second.Status);
        Assert.NotSame(first.Snapshot, second.Snapshot);
        Assert.Equal(2, source.CallCount);
    }

    [Fact]
    public async Task ExpiredSnapshotIsNeverServedWhenRefreshFails()
    {
        using var rsa = RSA.Create(2048);
        var unavailable = new CommunityGoogleJwksSourceResult(
            CommunityGoogleJwksSourceStatus.Unavailable,
            [],
            TimeSpan.Zero);
        var source = new SequenceSource(
            Success(rsa, TimeSpan.FromMinutes(1)),
            unavailable,
            unavailable);
        var clock = new ManualTimeProvider(Now);
        var cache = new CommunityGoogleJwksSnapshotCache(source, clock);

        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Available,
            (await cache.GetAsync(CancellationToken.None)).Status);
        clock.UtcNow = Now.AddMinutes(1);
        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Unavailable,
            (await cache.GetAsync(CancellationToken.None)).Status);
        clock.UtcNow = Now.AddSeconds(30);
        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Unavailable,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(3, source.CallCount);
    }

    [Fact]
    public async Task ConcurrentColdCallersShareOneRefresh()
    {
        using var rsa = RSA.Create(2048);
        var completion =
            new TaskCompletionSource<CommunityGoogleJwksSourceResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new ControlledSource(completion.Task);
        var cache = new CommunityGoogleJwksSnapshotCache(
            source,
            new ManualTimeProvider(Now));

        var calls = Enumerable.Range(0, 24)
            .Select(_ => cache.GetAsync(CancellationToken.None).AsTask())
            .ToArray();
        Assert.True(SpinWait.SpinUntil(() => source.CallCount == 1, TimeSpan.FromSeconds(2)));
        completion.SetResult(Success(rsa, TimeSpan.FromMinutes(5)));
        var results = await Task.WhenAll(calls);

        Assert.All(
            results,
            result => Assert.Equal(CommunityGoogleJwksCacheStatus.Available, result.Status));
        Assert.Single(results.Select(result => result.Snapshot).Distinct());
        Assert.Equal(1, source.CallCount);
    }

    [Fact]
    public async Task CancellingOneWaiterDoesNotCancelSharedRefresh()
    {
        using var rsa = RSA.Create(2048);
        var completion =
            new TaskCompletionSource<CommunityGoogleJwksSourceResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new ControlledSource(completion.Task);
        var cache = new CommunityGoogleJwksSnapshotCache(
            source,
            new ManualTimeProvider(Now));
        using var cancellation = new CancellationTokenSource();

        var cancelled = cache.GetAsync(cancellation.Token).AsTask();
        var winner = cache.GetAsync(CancellationToken.None).AsTask();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await cancelled);
        completion.SetResult(Success(rsa, TimeSpan.FromMinutes(5)));

        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Available,
            (await winner).Status);
        Assert.Equal(1, source.CallCount);
        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Available,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(1, source.CallCount);
    }

    [Fact]
    public async Task UnavailableAndMalformedSourceResultsRetryLater()
    {
        using var rsa = RSA.Create(2048);
        var source = new SequenceSource(
            new CommunityGoogleJwksSourceResult(
                CommunityGoogleJwksSourceStatus.Unavailable,
                [],
                TimeSpan.Zero),
            new CommunityGoogleJwksSourceResult(
                CommunityGoogleJwksSourceStatus.Succeeded,
                Encoding.UTF8.GetBytes("""{"keys":[]}"""),
                TimeSpan.FromMinutes(5)),
            Success(rsa, TimeSpan.FromMinutes(5)));
        var cache = new CommunityGoogleJwksSnapshotCache(
            source,
            new ManualTimeProvider(Now));

        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Unavailable,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Unavailable,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Available,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(3, source.CallCount);
    }

    [Theory]
    [InlineData(InvalidSourceResult.SuccessWithoutDocument)]
    [InlineData(InvalidSourceResult.UnavailableWithDocument)]
    [InlineData(InvalidSourceResult.FreshnessTooShort)]
    [InlineData(InvalidSourceResult.FreshnessTooLong)]
    [InlineData(InvalidSourceResult.UnknownStatus)]
    public async Task InconsistentSourceResultFailsClosed(InvalidSourceResult mutation)
    {
        var invalid = mutation switch
        {
            InvalidSourceResult.SuccessWithoutDocument =>
                new CommunityGoogleJwksSourceResult(
                    CommunityGoogleJwksSourceStatus.Succeeded,
                    [],
                    TimeSpan.FromMinutes(5)),
            InvalidSourceResult.UnavailableWithDocument =>
                new CommunityGoogleJwksSourceResult(
                    CommunityGoogleJwksSourceStatus.Unavailable,
                    "unexpected"u8,
                    TimeSpan.Zero),
            InvalidSourceResult.FreshnessTooShort =>
                new CommunityGoogleJwksSourceResult(
                    CommunityGoogleJwksSourceStatus.Succeeded,
                    "{}"u8,
                    TimeSpan.FromSeconds(59)),
            InvalidSourceResult.FreshnessTooLong =>
                new CommunityGoogleJwksSourceResult(
                    CommunityGoogleJwksSourceStatus.Succeeded,
                    "{}"u8,
                    TimeSpan.FromHours(24).Add(TimeSpan.FromTicks(1))),
            _ => new CommunityGoogleJwksSourceResult(
                (CommunityGoogleJwksSourceStatus)7,
                [],
                TimeSpan.Zero),
        };
        var cache = new CommunityGoogleJwksSnapshotCache(
            new SequenceSource(invalid),
            new ManualTimeProvider(Now));

        var result = await cache.GetAsync(CancellationToken.None);

        Assert.Equal(CommunityGoogleJwksCacheStatus.Unavailable, result.Status);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public async Task SourceExceptionIsGenericAndRetryable()
    {
        using var rsa = RSA.Create(2048);
        var source = new ThrowThenSucceedSource(Success(rsa, TimeSpan.FromMinutes(5)));
        var cache = new CommunityGoogleJwksSnapshotCache(
            source,
            new ManualTimeProvider(Now));

        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Unavailable,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(
            CommunityGoogleJwksCacheStatus.Available,
            (await cache.GetAsync(CancellationToken.None)).Status);
        Assert.Equal(2, source.CallCount);
    }

    [Fact]
    public async Task CachedVerifierUsesFreshSnapshotAndReturnsTokenFreeIdentity()
    {
        using var rsa = RSA.Create(2048);
        var cache = new CommunityGoogleJwksSnapshotCache(
            new SequenceSource(Success(rsa, TimeSpan.FromMinutes(5))),
            new ManualTimeProvider(Now));
        using var token = Secret(Issue(rsa));

        var result = await new CommunityGoogleCachedJwksIdTokenVerifier(cache)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Verified, result.Status);
        Assert.Equal("cached-google-subject", result.VerifiedIdentity!.Subject);
    }

    [Fact]
    public void SourceResultOwnsDocumentAndRedactsIt()
    {
        var mutable = Encoding.UTF8.GetBytes("""{"keys":["sensitive-public-key"]}""");
        var result = new CommunityGoogleJwksSourceResult(
            CommunityGoogleJwksSourceStatus.Succeeded,
            mutable,
            TimeSpan.FromMinutes(5));
        Array.Clear(mutable);
        var copy = new byte[result.DocumentLength];

        result.CopyDocumentTo(copy);

        Assert.Contains("sensitive-public-key", Encoding.UTF8.GetString(copy));
        Assert.DoesNotContain("sensitive-public-key", result.ToString(), StringComparison.Ordinal);
    }

    private static CommunityGoogleJwksSourceResult Success(RSA rsa, TimeSpan freshFor) =>
        new(
            CommunityGoogleJwksSourceStatus.Succeeded,
            Encoding.UTF8.GetBytes(Jwks(rsa)),
            freshFor);

    private static string Jwks(RSA rsa)
    {
        var parameters = rsa.ExportParameters(false);
        return $$"""
        {"keys":[{"kty":"RSA","use":"sig","alg":"RS256","kid":"{{KeyId}}",
        "n":"{{Encode(parameters.Modulus!)}}","e":"{{Encode(parameters.Exponent!)}}"}]}
        """;
    }

    private static string Issue(RSA rsa)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, string>
            {
                ["alg"] = "RS256",
                ["kid"] = KeyId,
                ["typ"] = "JWT",
            });
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, object>
            {
                ["iss"] = "https://accounts.google.com",
                ["sub"] = "cached-google-subject",
                ["aud"] = ClientId,
                ["iat"] = Now.AddMinutes(-1).ToUnixTimeSeconds(),
                ["exp"] = Now.AddMinutes(59).ToUnixTimeSeconds(),
                ["nonce"] = RawNonce,
            });
        var signingInput = $"{Encode(header)}.{Encode(payload)}";
        var signature = rsa.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Encode(signature)}";
    }

    private static CommunityGoogleIdTokenVerificationRequest Request(
        ProtectedConfigurationSecret token) =>
        new(
            IdentityContractValidator.CurrentVersion,
            token,
            ClientId,
            Encode(SHA256.HashData(Encoding.ASCII.GetBytes(RawNonce))),
            Now);

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes(value));

    private static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class ManualTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        internal DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class SequenceSource(
        params CommunityGoogleJwksSourceResult[] results) : ICommunityGoogleJwksSource
    {
        private readonly ConcurrentQueue<CommunityGoogleJwksSourceResult> results =
            new(results);
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public ValueTask<CommunityGoogleJwksSourceResult> FetchAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref callCount);
            if (!results.TryDequeue(out var result))
            {
                throw new InvalidOperationException("No queued JWKS result.");
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class ControlledSource(
        Task<CommunityGoogleJwksSourceResult> result) : ICommunityGoogleJwksSource
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public async ValueTask<CommunityGoogleJwksSourceResult> FetchAsync(
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref callCount);
            return await result.WaitAsync(cancellationToken);
        }
    }

    private sealed class ThrowThenSucceedSource(
        CommunityGoogleJwksSourceResult success) : ICommunityGoogleJwksSource
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public ValueTask<CommunityGoogleJwksSourceResult> FetchAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Interlocked.Increment(ref callCount) == 1)
            {
                throw new InvalidOperationException("Synthetic source failure.");
            }

            return ValueTask.FromResult(success);
        }
    }

    public enum InvalidSourceResult
    {
        SuccessWithoutDocument,
        UnavailableWithDocument,
        FreshnessTooShort,
        FreshnessTooLong,
        UnknownStatus,
    }
}
