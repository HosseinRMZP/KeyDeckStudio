using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityInMemoryProviderAuthorizationAttemptStoreTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly string StateHash = Hash(0x11);
    private static readonly string NonceHash = Hash(0x22);

    [Fact]
    public async Task ConcurrentConsumeHasExactlyOneWinner()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));

        var tasks = Enumerable.Range(0, 32)
            .Select(_ => Task.Run(async () =>
                await store.TryConsumeAsync(Request(state), CancellationToken.None)))
            .ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status == ProviderAuthorizationAttemptConsumeStatus.Consumed);
        Assert.Equal(
            31,
            results.Count(result =>
                result.Status == ProviderAuthorizationAttemptConsumeStatus.AlreadyConsumed));
    }

    [Fact]
    public async Task WrongStateDoesNotConsumeTheAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));

        var mismatch = await store.TryConsumeAsync(
            Request(state) with { StateHash = Hash(0x44) },
            CancellationToken.None);
        var exact = await store.TryConsumeAsync(Request(state), CancellationToken.None);

        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.NotFound, mismatch.Status);
        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.Consumed, exact.Status);
    }

    [Fact]
    public async Task VerifierRequiresConsumptionAndCanBeTakenExactlyOnce()
    {
        var factory = new CapturingBufferFactory();
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore(factory);
        var state = State();
        var verifier = Verifier();
        Assert.True(store.TryAdd(state, verifier));
        var destination = new byte[128];

        Assert.Equal(
            CommunityTransientSecretTakeStatus.AttemptNotConsumed,
            store.TryTakeProviderVerifier(
                state.ProviderSecretLease,
                Now.AddMinutes(1),
                destination,
                out _));

        await store.TryConsumeAsync(Request(state), CancellationToken.None);
        var status = store.TryTakeProviderVerifier(
            state.ProviderSecretLease,
            Now.AddMinutes(1),
            destination,
            out var written);

        Assert.Equal(CommunityTransientSecretTakeStatus.Taken, status);
        Assert.Equal(verifier.Length, written);
        Assert.Equal(verifier, destination[..written]);
        Assert.All(factory.LastBuffer!, value => Assert.Equal(0, value));
        Assert.Equal(
            CommunityTransientSecretTakeStatus.NotFound,
            store.TryTakeProviderVerifier(
                state.ProviderSecretLease,
                Now.AddMinutes(1),
                destination,
                out _));
    }

    [Fact]
    public async Task SmallDestinationDoesNotDestroyVerifier()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        var verifier = Verifier();
        Assert.True(store.TryAdd(state, verifier));
        await store.TryConsumeAsync(Request(state), CancellationToken.None);

        Assert.Equal(
            CommunityTransientSecretTakeStatus.DestinationTooSmall,
            store.TryTakeProviderVerifier(
                state.ProviderSecretLease,
                Now.AddMinutes(1),
                new byte[42],
                out _));
        var destination = new byte[128];
        Assert.Equal(
            CommunityTransientSecretTakeStatus.Taken,
            store.TryTakeProviderVerifier(
                state.ProviderSecretLease,
                Now.AddMinutes(1),
                destination,
                out var written));
        Assert.Equal(verifier, destination[..written]);
    }

    [Fact]
    public void ExpiryAndPruningClearOwnedBuffers()
    {
        var factory = new CapturingBufferFactory();
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore(factory);
        var first = State();
        Assert.True(store.TryAdd(first, Verifier()));
        var firstBuffer = factory.LastBuffer!;

        Assert.Equal(1, store.PruneExpired(first.ExpiresAt));
        Assert.All(firstBuffer, value => Assert.Equal(0, value));

        var second = State();
        Assert.True(store.TryAdd(second, Verifier()));
        var secondBuffer = factory.LastBuffer!;
        Assert.Equal(
            CommunityTransientSecretTakeStatus.Expired,
            store.TryTakeProviderVerifier(
                second.ProviderSecretLease,
                second.ExpiresAt,
                new byte[128],
                out _));
        Assert.All(secondBuffer, value => Assert.Equal(0, value));
    }

    [Fact]
    public async Task ExpiredConsumeClearsVerifierImmediately()
    {
        var factory = new CapturingBufferFactory();
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore(factory);
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var owned = factory.LastBuffer!;

        var result = await store.TryConsumeAsync(
            Request(state) with { ConsumedAt = state.ExpiresAt },
            CancellationToken.None);

        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.Expired, result.Status);
        Assert.All(owned, value => Assert.Equal(0, value));
        Assert.Equal(
            CommunityTransientSecretTakeStatus.NotFound,
            store.TryTakeProviderVerifier(
                state.ProviderSecretLease,
                state.ExpiresAt,
                new byte[128],
                out _));
    }

    [Fact]
    public void CapacityAndSecretReferencesAreBounded()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var first = State();
        Assert.True(store.TryAdd(first, Verifier()));
        Assert.False(store.TryAdd(first, Verifier()));
        var duplicateReference = State();
        Assert.False(store.TryAdd(
            duplicateReference with
            {
                ProviderSecretLease = duplicateReference.ProviderSecretLease with
                {
                    ReferenceId = first.ProviderSecretLease.ReferenceId,
                },
            },
            Verifier()));

        for (var index = 1; index < CommunityInMemoryProviderAuthorizationAttemptStore.MaximumAttempts; index++)
        {
            Assert.True(store.TryAdd(State(), Verifier()));
        }

        Assert.False(store.TryAdd(State(), Verifier()));
    }

    [Theory]
    [InlineData(42, 'A')]
    [InlineData(129, 'A')]
    [InlineData(43, '!')]
    public void InvalidVerifierIsRejectedWithoutAllocation(int length, char value)
    {
        var factory = new CapturingBufferFactory();
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore(factory);
        var verifier = Encoding.ASCII.GetBytes(new string(value, length));

        Assert.Throws<ArgumentException>(() => store.TryAdd(State(), verifier));
        Assert.Null(factory.LastBuffer);
    }

    [Fact]
    public async Task CancellationDoesNotConsumeState()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await store.TryConsumeAsync(Request(state), cancellation.Token));
        var exact = await store.TryConsumeAsync(Request(state), CancellationToken.None);
        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.Consumed, exact.Status);
    }

    [Fact]
    public async Task DisposeIsIdempotentClearsSecretsAndRejectsUse()
    {
        var factory = new CapturingBufferFactory();
        var store = new CommunityInMemoryProviderAuthorizationAttemptStore(factory);
        var state = State();
        Assert.True(store.TryAdd(state, Verifier()));
        var owned = factory.LastBuffer!;

        store.Dispose();
        store.Dispose();

        Assert.All(owned, value => Assert.Equal(0, value));
        Assert.Contains("Disposed", store.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(StateHash, store.ToString(), StringComparison.Ordinal);
        Assert.Throws<ObjectDisposedException>(() => store.TryAdd(State(), Verifier()));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await store.TryConsumeAsync(Request(state), CancellationToken.None));
    }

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

    private static ProviderAuthorizationAttemptConsumeRequest Request(
        ProviderAuthorizationAttemptState state) =>
        new(
            IdentityContractValidator.CurrentVersion,
            state.Id,
            StateHash,
            Now.AddMinutes(1));

    private static byte[] Verifier() =>
        Encoding.ASCII.GetBytes(
            "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A");

    private static string Hash(byte value)
    {
        var input = Enumerable.Repeat(value, 32).ToArray();
        try
        {
            return Convert.ToBase64String(SHA256.HashData(input))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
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
