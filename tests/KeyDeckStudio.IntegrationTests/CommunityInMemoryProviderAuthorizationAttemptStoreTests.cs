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
    public async Task CorrelationResolvesWithoutConsumingAndDisappearsWithAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        using var correlation = Correlation(0x51);
        Assert.True(store.TryAdd(state, Verifier(), correlation));

        var first = await store.ResolveAsync(
            correlation,
            Now.AddMinutes(1),
            CancellationToken.None);
        var second = await store.ResolveAsync(
            correlation,
            Now.AddMinutes(1),
            CancellationToken.None);
        await store.TryConsumeAsync(Request(state), CancellationToken.None);
        using var taken = store.TryTakeProviderVerifier(
            state.ProviderSecretLease,
            Now.AddMinutes(1)).Secret;
        var removed = await store.ResolveAsync(
            correlation,
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.Resolved, first.Status);
        Assert.Equal(state.Id, first.AuthorizationAttemptId);
        Assert.Equal(first, second);
        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.NotFound, removed.Status);
        Assert.Null(removed.AuthorizationAttemptId);
        Assert.DoesNotContain(state.Id.ToString(), first.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrongCorrelationDoesNotAffectExactReference()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        using var exact = Correlation(0x52);
        using var wrong = Correlation(0x53);
        Assert.True(store.TryAdd(state, Verifier(), exact));

        var mismatch = await store.ResolveAsync(
            wrong,
            Now.AddMinutes(1),
            CancellationToken.None);
        var resolved = await store.ResolveAsync(
            exact,
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.NotFound, mismatch.Status);
        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.Resolved, resolved.Status);
        Assert.Equal(state.Id, resolved.AuthorizationAttemptId);
    }

    [Fact]
    public async Task ExpiredCorrelationRemovesAttemptAndClearsVerifier()
    {
        var buffers = new CapturingBufferFactory();
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore(buffers);
        var state = State();
        using var correlation = Correlation(0x54);
        Assert.True(store.TryAdd(state, Verifier(), correlation));
        var ownedVerifier = buffers.LastBuffer!;

        var result = await store.ResolveAsync(
            correlation,
            state.ExpiresAt,
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.Expired, result.Status);
        Assert.Null(result.AuthorizationAttemptId);
        Assert.All(ownedVerifier, value => Assert.Equal(0, value));
    }

    [Fact]
    public async Task InvalidOrDisposedCorrelationFailsWithoutPartialAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        using var invalid = ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(new string('!', 43)));
        Assert.False(store.TryAdd(state, Verifier(), invalid));
        Assert.True(store.TryAdd(state, Verifier()));

        var disposed = Correlation(0x55);
        disposed.Dispose();
        var result = await store.ResolveAsync(
            disposed,
            Now.AddMinutes(1),
            CancellationToken.None);

        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.NotFound, result.Status);
    }

    [Fact]
    public void DuplicateCorrelationDoesNotPartiallyInsertSecondAttempt()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var first = State();
        var second = State();
        using var shared = Correlation(0x56);
        using var distinct = Correlation(0x57);

        Assert.True(store.TryAdd(first, Verifier(), shared));
        Assert.False(store.TryAdd(second, Verifier(), shared));
        Assert.True(store.TryAdd(second, Verifier(), distinct));
    }

    [Fact]
    public async Task CorrelationResolutionHonorsCallerCancellation()
    {
        using var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        var state = State();
        using var correlation = Correlation(0x58);
        Assert.True(store.TryAdd(state, Verifier(), correlation));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await store.ResolveAsync(
                correlation,
                Now.AddMinutes(1),
                cancellation.Token));
        var exact = await store.ResolveAsync(
            correlation,
            Now.AddMinutes(1),
            CancellationToken.None);
        Assert.Equal(CommunityGoogleCallbackCorrelationStatus.Resolved, exact.Status);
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
        using var correlation = Correlation(0x59);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await store.ResolveAsync(
                correlation,
                Now.AddMinutes(1),
                CancellationToken.None));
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

    private static ProtectedConfigurationSecret Correlation(byte value) =>
        ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(
                Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
                    .TrimEnd('=')
                    .Replace('+', '-')
                    .Replace('/', '_')));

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
