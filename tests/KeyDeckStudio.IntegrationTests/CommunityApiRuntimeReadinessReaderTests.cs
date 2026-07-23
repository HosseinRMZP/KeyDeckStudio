using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiRuntimeReadinessReaderTests
{
    [Fact]
    public async Task ProductionSourceReturnsUnavailableEvidence()
    {
        var result = await CommunityApiRuntimeReadinessReader.ReadAsync(
            UnavailableCommunityApiRuntimeReadinessSource.Instance,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityApiRuntimeReadinessEvidence.Unavailable, result);
    }

    [Fact]
    public async Task ExactSourceEvidencePassesThrough()
    {
        var expected = new CommunityApiRuntimeReadinessEvidence(
            1,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch.AddMinutes(1),
            RepositoryReady: true,
            MigrationsCurrent: false,
            ResolvedSigningKeyReference: null,
            ResolvedProviderRegistrationReference: null);
        var source = new DelegateSource(_ => ValueTask.FromResult(expected));

        var result = await CommunityApiRuntimeReadinessReader.ReadAsync(
            source,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        Assert.Equal(1, source.CallCount);
    }

    [Fact]
    public async Task TimeoutCancelsSourceAndReturnsUnavailable()
    {
        var sourceCancellation = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new DelegateSource(
            async cancellationToken =>
            {
                using var registration = cancellationToken.Register(sourceCancellation.SetResult);
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return CommunityApiRuntimeReadinessEvidence.Unavailable;
            });

        var result = await CommunityApiRuntimeReadinessReader.ReadAsync(
            source,
            TimeSpan.FromMilliseconds(25),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityApiRuntimeReadinessEvidence.Unavailable, result);
        await sourceCancellation.Task.WaitAsync(
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var callerCancellation = new CancellationTokenSource();
        var source = new DelegateSource(
            async cancellationToken =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return CommunityApiRuntimeReadinessEvidence.Unavailable;
            });

        callerCancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await CommunityApiRuntimeReadinessReader.ReadAsync(
                source,
                TimeSpan.FromSeconds(1),
                callerCancellation.Token));
        Assert.Equal(0, source.CallCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(5001)]
    public async Task InvalidTimeoutIsRejected(int milliseconds)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await CommunityApiRuntimeReadinessReader.ReadAsync(
                UnavailableCommunityApiRuntimeReadinessSource.Instance,
                TimeSpan.FromMilliseconds(milliseconds),
                TestContext.Current.CancellationToken));
    }

    private sealed class DelegateSource(
        Func<CancellationToken, ValueTask<CommunityApiRuntimeReadinessEvidence>> read) :
        ICommunityApiRuntimeReadinessSource
    {
        public int CallCount { get; private set; }

        public ValueTask<CommunityApiRuntimeReadinessEvidence> ReadAsync(
            CancellationToken cancellationToken)
        {
            CallCount++;
            return read(cancellationToken);
        }
    }
}
