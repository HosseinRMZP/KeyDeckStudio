using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationCallbackCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly string RawState = Encode(0x11);
    private static readonly string StateHash = HashText(RawState);
    private static readonly string NonceHash = HashText(Encode(0x22));

    [Fact]
    public async Task ExactCallbackConsumesStateExchangesAndDisposesSecrets()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        var verifier = Verifier();
        Assert.True(store.TryAdd(state, verifier));
        var exchange = new RecordingExchange(Verified());
        var coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            store,
            exchange);

        var result = await coordinator.CompleteAsync(
            Success(state),
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, result.Status);
        Assert.Equal("google-subject-123", result.VerifiedIdentity!.Subject);
        Assert.Equal(1, exchange.CallCount);
        Assert.Equal("4/provider-authorization-code", exchange.Code);
        Assert.Equal(verifier, exchange.Verifier);
        Assert.True(exchange.Request!.AuthorizationCode.IsDisposed);
        Assert.True(exchange.Request.ProviderPkceVerifier.IsDisposed);
        Assert.DoesNotContain(
            result.VerifiedIdentity.Subject,
            result.ToString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CommunityGoogleAuthorizationError.AccessDenied, CommunityGoogleCallbackCompletionStatus.Cancelled)]
    [InlineData(CommunityGoogleAuthorizationError.ServerError, CommunityGoogleCallbackCompletionStatus.Failed)]
    [InlineData(CommunityGoogleAuthorizationError.TemporarilyUnavailable, CommunityGoogleCallbackCompletionStatus.Failed)]
    public async Task ErrorCallbackConsumesAndClearsWithoutExchange(
        CommunityGoogleAuthorizationError error,
        CommunityGoogleCallbackCompletionStatus expected)
    {
        var factory = new CapturingBufferFactory();
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore(factory);
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var owned = factory.LastBuffer!;
        var exchange = new RecordingExchange(Verified());
        var coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            store,
            exchange);

        var result = await coordinator.CompleteAsync(
            Error(state, error),
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.VerifiedIdentity);
        Assert.Equal(0, exchange.CallCount);
        Assert.All(owned, value => Assert.Equal(0, value));
    }

    [Fact]
    public async Task WrongStateFailsWithoutConsumingAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var exchange = new RecordingExchange(Verified());
        var coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            store,
            exchange);

        var wrong = await coordinator.CompleteAsync(
            Success(state) with { State = Encode(0x44) },
            Now.AddMinutes(1),
            CancellationToken.None);
        var exact = await coordinator.CompleteAsync(
            Success(state),
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, wrong.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, exact.Status);
        Assert.Equal(1, exchange.CallCount);
    }

    [Fact]
    public async Task ConcurrentReplayInvokesExchangeExactlyOnce()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var exchange = new RecordingExchange(Verified(), delay: TimeSpan.FromMilliseconds(25));
        var coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            store,
            exchange);

        var tasks = Enumerable.Range(0, 16)
            .Select(_ => coordinator.CompleteAsync(
                Success(state),
                Now.AddMinutes(1),
                CancellationToken.None).AsTask())
            .ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status == CommunityGoogleCallbackCompletionStatus.Verified);
        Assert.Equal(
            15,
            results.Count(result =>
                result.Status == CommunityGoogleCallbackCompletionStatus.Failed));
        Assert.Equal(1, exchange.CallCount);
    }

    [Theory]
    [InlineData(CommunityGoogleCodeExchangeStatus.Rejected)]
    [InlineData(CommunityGoogleCodeExchangeStatus.Unavailable)]
    public async Task ClosedExchangeFailureMapsToGenericFailure(
        CommunityGoogleCodeExchangeStatus status)
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var exchange = new RecordingExchange(
            new CommunityGoogleAuthorizationCodeExchangeResult(status, null));

        var result = await new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            store,
            exchange).CompleteAsync(
                Success(state),
                Now.AddMinutes(1),
                CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, result.Status);
        Assert.Null(result.VerifiedIdentity);
        Assert.True(exchange.Request!.AuthorizationCode.IsDisposed);
        Assert.True(exchange.Request.ProviderPkceVerifier.IsDisposed);
    }

    [Fact]
    public async Task InvalidOrThrowingExchangeFailsAndDisposesSecrets()
    {
        using var invalidStore = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var invalidState = State();
        Assert.True(invalidStore.TryAdd(invalidState, Verifier()));
        var invalidExchange = new RecordingExchange(
            new CommunityGoogleAuthorizationCodeExchangeResult(
                CommunityGoogleCodeExchangeStatus.Verified,
                null));
        var invalid = await new CommunityGoogleAuthorizationCallbackCoordinator(
            invalidStore,
            invalidStore,
            invalidExchange).CompleteAsync(
                Success(invalidState),
                Now.AddMinutes(1),
                CancellationToken.None);

        using var throwingStore = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var throwingState = State();
        Assert.True(throwingStore.TryAdd(throwingState, Verifier()));
        var throwingExchange = new RecordingExchange(Verified(), throwFailure: true);
        var throwing = await new CommunityGoogleAuthorizationCallbackCoordinator(
            throwingStore,
            throwingStore,
            throwingExchange).CompleteAsync(
                Success(throwingState),
                Now.AddMinutes(1),
                CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, invalid.Status);
        Assert.True(invalidExchange.Request!.AuthorizationCode.IsDisposed);
        Assert.True(invalidExchange.Request.ProviderPkceVerifier.IsDisposed);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, throwing.Status);
        Assert.True(throwingExchange.Request!.AuthorizationCode.IsDisposed);
        Assert.True(throwingExchange.Request.ProviderPkceVerifier.IsDisposed);
    }

    [Fact]
    public async Task InvalidCallbackTimeAndMissingVerifierFailBeforeExchange()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var exchange = new RecordingExchange(Verified());
        var coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            new MissingVerifierConsumer(),
            exchange);

        var invalidCallback = await coordinator.CompleteAsync(
            Success(state) with { AuthorizationCode = null },
            Now.AddMinutes(1),
            CancellationToken.None);
        var invalidTime = await coordinator.CompleteAsync(
            Success(state),
            Now.ToOffset(TimeSpan.FromHours(1)),
            CancellationToken.None);
        var missing = await coordinator.CompleteAsync(
            Success(state),
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, invalidCallback.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, invalidTime.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, missing.Status);
        Assert.Equal(0, exchange.CallCount);
    }

    [Fact]
    public async Task CallerCancellationPropagatesAndDoesNotConsume()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var exchange = new RecordingExchange(Verified());
        var coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            store,
            store,
            exchange);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await coordinator.CompleteAsync(
                Success(state),
                Now.AddMinutes(1),
                cancellation.Token));
        var exact = await coordinator.CompleteAsync(
            Success(state),
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, exact.Status);
        Assert.Equal(1, exchange.CallCount);
    }

    private static CommunityGoogleAuthorizationCallback Success(
        ProviderAuthorizationAttemptState state) =>
        new(
            IdentityContractValidator.CurrentVersion,
            state.Id,
            RawState,
            "4/provider-authorization-code",
            null);

    private static CommunityGoogleAuthorizationCallback Error(
        ProviderAuthorizationAttemptState state,
        CommunityGoogleAuthorizationError error) =>
        new(
            IdentityContractValidator.CurrentVersion,
            state.Id,
            RawState,
            null,
            error);

    private static ProviderAuthorizationAttemptState State()
    {
        var id = Guid.NewGuid();
        var expiresAt = Now.AddMinutes(5);
        return new ProviderAuthorizationAttemptState(
            IdentityContractValidator.CurrentVersion,
            id,
            ExternalAuthorizationProvider.Google,
            new Uri("http://127.0.0.1:49152/callback/random-path"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A"),
            StateHash,
            NonceHash,
            new TransientSecretLease(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                id,
                TransientSecretPurpose.ProviderPkceVerifier,
                Now,
                expiresAt),
            Now,
            expiresAt,
            null,
            1);
    }

    private static CommunityGoogleAuthorizationCodeExchangeResult Verified() =>
        new(
            CommunityGoogleCodeExchangeStatus.Verified,
            new ExternalIdentityKey(
                IdentityContractValidator.CurrentVersion,
                CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
                "google-subject-123"));

    private static byte[] Verifier() =>
        Encoding.ASCII.GetBytes(
            "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A");

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static string HashText(string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        try
        {
            return Convert.ToBase64String(SHA256.HashData(bytes))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private sealed class RecordingExchange(
        CommunityGoogleAuthorizationCodeExchangeResult result,
        TimeSpan? delay = null,
        bool throwFailure = false)
        : ICommunityGoogleAuthorizationCodeExchange
    {
        private int callCount;

        public int CallCount => Volatile.Read(ref callCount);

        public CommunityGoogleAuthorizationCodeExchangeRequest? Request { get; private set; }

        public string? Code { get; private set; }

        public byte[]? Verifier { get; private set; }

        public async ValueTask<CommunityGoogleAuthorizationCodeExchangeResult>
            ExchangeAndVerifyAsync(
                CommunityGoogleAuthorizationCodeExchangeRequest request,
                CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref callCount);
            Request = request;
            if (delay is not null)
            {
                await Task.Delay(delay.Value, cancellationToken);
            }

            Code = ReadAscii(request.AuthorizationCode);
            Verifier = ReadBytes(request.ProviderPkceVerifier);
            if (throwFailure)
            {
                throw new InvalidOperationException("Synthetic exchange failure.");
            }

            return result;
        }

        private static string ReadAscii(ProtectedConfigurationSecret secret) =>
            Encoding.ASCII.GetString(ReadBytes(secret));

        private static byte[] ReadBytes(ProtectedConfigurationSecret secret)
        {
            var bytes = new byte[secret.Length];
            secret.CopyTo(bytes);
            return bytes;
        }
    }

    private sealed class MissingVerifierConsumer :
        ICommunityProviderPkceVerifierConsumer
    {
        public CommunityTransientSecretTakeResult TryTakeProviderVerifier(
            TransientSecretLease lease,
            DateTimeOffset observedAt) =>
            new(CommunityTransientSecretTakeStatus.NotFound, null);
    }

    private sealed class CapturingBufferFactory :
        ICommunityTransientSecretBufferFactory
    {
        public byte[]? LastBuffer { get; private set; }

        public byte[] CreateCopy(ReadOnlySpan<byte> value)
        {
            LastBuffer = value.ToArray();
            return LastBuffer;
        }
    }
}
