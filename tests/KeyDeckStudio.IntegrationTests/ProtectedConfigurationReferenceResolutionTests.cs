using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class ProtectedConfigurationReferenceResolutionTests
{
    [Fact]
    public void SecretOwnsCopyAndRejectsUseAfterDispose()
    {
        var source = Encoding.UTF8.GetBytes("bounded-secret");
        using var secret = ProtectedConfigurationSecret.Create(source);
        source.AsSpan().Clear();
        Span<byte> destination = stackalloc byte[secret.Length];

        secret.CopyTo(destination);

        Assert.Equal("bounded-secret", Encoding.UTF8.GetString(destination));
        destination.Clear();
        secret.Dispose();
        Assert.True(secret.IsDisposed);
        Assert.Equal(0, secret.Length);
        Assert.Throws<ObjectDisposedException>(() => secret.CopyTo(stackalloc byte[32]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4097)]
    public void SecretRejectsEmptyOrOversizedValue(int length)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProtectedConfigurationSecret.Create(new byte[length]));
    }

    [Fact]
    public void SecretDiagnosticsAreAlwaysRedacted()
    {
        using var secret = Secret("never-log-this");

        var text = secret.ToString();

        Assert.Contains("[REDACTED]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("never-log-this", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AvailableSecretPassesThroughAsOwnedBuffer()
    {
        using var expected = Secret("database-reference-value");
        var resolver = new DelegateResolver((_, _) => ValueTask.FromResult<ProtectedConfigurationSecret?>(expected));

        var actual = await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
            resolver,
            Reference(),
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Same(expected, actual);
        Assert.False(actual!.IsDisposed);
    }

    [Fact]
    public async Task ProductionResolverIsAlwaysUnavailable()
    {
        var result = await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
            UnavailableProtectedConfigurationReferenceResolver.Instance,
            Reference(),
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    [Fact]
    public async Task TimeoutReturnsUnavailableAndDisposesLateSecret()
    {
        var completion = new TaskCompletionSource<ProtectedConfigurationSecret?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var resolver = new DelegateResolver((_, _) => new ValueTask<ProtectedConfigurationSecret?>(completion.Task));

        var result = await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
            resolver,
            Reference(),
            TimeSpan.FromMilliseconds(10),
            TestContext.Current.CancellationToken);
        var late = Secret("late-secret");
        completion.SetResult(late);

        Assert.Null(result);
        await WaitUntilAsync(() => late.IsDisposed);
        Assert.True(late.IsDisposed);
    }

    [Fact]
    public async Task ResolverFailureReturnsUnavailable()
    {
        var resolver = new DelegateResolver(
            (_, _) => ValueTask.FromException<ProtectedConfigurationSecret?>(
                new InvalidOperationException("external detail")));

        var result = await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
            resolver,
            Reference(),
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        var resolver = new DelegateResolver(
            async (_, token) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return null;
            });
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                Reference(),
                TimeSpan.FromSeconds(1),
                cancellation.Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5001)]
    public async Task InvalidTimeoutIsRejectedBeforeResolver(int milliseconds)
    {
        var calls = 0;
        var resolver = new DelegateResolver(
            (_, _) =>
            {
                calls++;
                return ValueTask.FromResult<ProtectedConfigurationSecret?>(null);
            });

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                Reference(),
                TimeSpan.FromMilliseconds(milliseconds),
                TestContext.Current.CancellationToken));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task MalformedReferenceIsRejectedBeforeResolver()
    {
        var calls = 0;
        var resolver = new DelegateResolver(
            (_, _) =>
            {
                calls++;
                return ValueTask.FromResult<ProtectedConfigurationSecret?>(null);
            });
        var malformed = new ProtectedConfigurationReference(
            1,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            "contains a space");

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                malformed,
                TimeSpan.FromSeconds(1),
                TestContext.Current.CancellationToken));
        Assert.Equal(0, calls);
    }

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.UTF8.GetBytes(value));

    private static ProtectedConfigurationReference Reference() =>
        new(
            1,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            "community/postgresql/current");

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 20 && !condition(); attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private sealed class DelegateResolver(
        Func<ProtectedConfigurationReference, CancellationToken, ValueTask<ProtectedConfigurationSecret?>> resolve) :
        IProtectedConfigurationReferenceResolver
    {
        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken) =>
            resolve(reference, cancellationToken);
    }
}
