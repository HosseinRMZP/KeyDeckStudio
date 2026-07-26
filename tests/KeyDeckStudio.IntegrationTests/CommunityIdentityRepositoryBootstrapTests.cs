using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityRepositoryBootstrapTests
{
    [Fact]
    public async Task ValidResolvedPayloadCreatesOwnedUnopenedCompositionAndClearsSecret()
    {
        var secret = Secret(
            "Host=db.example.com;Port=5432;Database=keydeck;Username=service;Password=strong-password");
        var resolver = new DelegateResolver(
            (_, _) => ValueTask.FromResult<ProtectedConfigurationSecret?>(secret));

        var result = await CommunityIdentityRepositoryBootstrap.CreateAsync(
            Intent(),
            resolver,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        Assert.Equal(CommunityIdentityRepositoryBootstrapFailure.None, result.Failure);
        Assert.NotNull(result.Composition);
        Assert.False(result.Composition.IsDisposed);
        Assert.True(secret.IsDisposed);
        Assert.NotNull(result.Composition.Repository);
        await result.Composition.DisposeAsync();
        Assert.True(result.Composition.IsDisposed);
    }

    [Fact]
    public async Task InvalidIntentFailsBeforeResolver()
    {
        var resolver = new DelegateResolver(
            (_, _) => throw new InvalidOperationException("must not resolve"));

        var result = await CommunityIdentityRepositoryBootstrap.CreateAsync(
            Intent() with { ConnectionReference = null },
            resolver,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityIdentityRepositoryBootstrapFailure.InvalidIntent,
            result.Failure);
        Assert.Equal(0, resolver.CallCount);
    }

    [Fact]
    public async Task MissingSecretFailsClosed()
    {
        var result = await CommunityIdentityRepositoryBootstrap.CreateAsync(
            Intent(),
            new DelegateResolver((_, _) =>
                ValueTask.FromResult<ProtectedConfigurationSecret?>(null)),
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityIdentityRepositoryBootstrapFailure.ConnectionSecretUnavailable,
            result.Failure);
        Assert.Null(result.Composition);
    }

    [Fact]
    public async Task InvalidConnectionPayloadFailsClosedAndIsDisposed()
    {
        var secret = Secret("Host=localhost;Password=do-not-log");

        var result = await CommunityIdentityRepositoryBootstrap.CreateAsync(
            Intent(),
            new DelegateResolver((_, _) =>
                ValueTask.FromResult<ProtectedConfigurationSecret?>(secret)),
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityIdentityRepositoryBootstrapFailure.InvalidConnectionPayload,
            result.Failure);
        Assert.True(secret.IsDisposed);
        Assert.DoesNotContain("do-not-log", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CallerCancellationPropagatesWithoutComposition()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await CommunityIdentityRepositoryBootstrap.CreateAsync(
                Intent(),
                new DelegateResolver((_, _) => default),
                TimeSpan.FromSeconds(1),
                cancellation.Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5001)]
    public async Task InvalidResolutionTimeoutIsRejected(int milliseconds)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await CommunityIdentityRepositoryBootstrap.CreateAsync(
                Intent(),
                new DelegateResolver((_, _) => default),
                TimeSpan.FromMilliseconds(milliseconds),
                TestContext.Current.CancellationToken));
    }

    private static CommunityIdentityPersistenceIntentConfiguration Intent() =>
        new(
            CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
            CommunityIdentityPersistenceProvider.PostgreSql,
            new ProtectedConfigurationReference(
                IdentityContractValidator.CurrentVersion,
                ProtectedConfigurationReferenceKind.ManagedSecretStore,
                "community/postgresql/current"),
            CommandTimeoutSeconds: 5,
            MaximumPoolSize: 10);

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.UTF8.GetBytes(value));

    private sealed class DelegateResolver(
        Func<ProtectedConfigurationReference, CancellationToken,
            ValueTask<ProtectedConfigurationSecret?>> resolve) :
        IProtectedConfigurationReferenceResolver
    {
        public int CallCount { get; private set; }

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return resolve(reference, cancellationToken);
        }
    }
}
