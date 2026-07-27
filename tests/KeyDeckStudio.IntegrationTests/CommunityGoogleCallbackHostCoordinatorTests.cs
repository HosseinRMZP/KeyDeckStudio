using System.Text;
using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleCallbackHostCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactRequestFlowsToOneCompleteOrderedResponse()
    {
        var flow = new RecordingFlow(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Cancelled,
                null));
        var coordinator = new CommunityGoogleCallbackHostCoordinator(flow);
        var sink = new RecordingSink();
        using var correlation = Correlation();

        await coordinator.HandleAsync(
            Request(correlation),
            sink,
            TestContext.Current.CancellationToken);

        Assert.Equal(1, flow.CallCount);
        Assert.Same(correlation, flow.Reference);
        Assert.False(correlation.IsDisposed);
        Assert.Equal(
            [
                "status:200",
                "header:Content-Type",
                "header:Cache-Control",
                "header:Referrer-Policy",
                "header:X-Content-Type-Options",
                "delete",
                "body",
            ],
            sink.Events);
        Assert.Equal(1, sink.DeleteCount);
    }

    [Fact]
    public async Task InvalidRequestSkipsFlowButWritesOneGenericFailure()
    {
        var flow = new RecordingFlow(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Cancelled,
                null));
        var coordinator = new CommunityGoogleCallbackHostCoordinator(flow);
        var sink = new RecordingSink();
        using var correlation = Correlation();
        var request = Request(correlation) with
        {
            DecodedQuery = [new("state", State())],
        };

        await coordinator.HandleAsync(
            request,
            sink,
            TestContext.Current.CancellationToken);

        Assert.Equal(0, flow.CallCount);
        Assert.Equal("status:400", sink.Events[0]);
        Assert.Equal(1, sink.DeleteCount);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task PreCancellationMutatesNeitherFlowNorSink()
    {
        var flow = new RecordingFlow(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Failed,
                null));
        var coordinator = new CommunityGoogleCallbackHostCoordinator(flow);
        var sink = new RecordingSink();
        using var correlation = Correlation();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await coordinator.HandleAsync(
                Request(correlation),
                sink,
                cancellation.Token));

        Assert.Equal(0, flow.CallCount);
        Assert.Empty(sink.Events);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task FlowCallerCancellationWritesNoResponse()
    {
        using var cancellation = new CancellationTokenSource();
        var coordinator = new CommunityGoogleCallbackHostCoordinator(
            new CancellingFlow(cancellation));
        var sink = new RecordingSink();
        using var correlation = Correlation();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await coordinator.HandleAsync(
                Request(correlation),
                sink,
                cancellation.Token));

        Assert.Empty(sink.Events);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task SinkFailurePropagatesWithoutRetryingFlowOrDeletion()
    {
        var flow = new RecordingFlow(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Failed,
                null));
        var coordinator = new CommunityGoogleCallbackHostCoordinator(flow);
        var sink = new RecordingSink(failOnBody: true);
        using var correlation = Correlation();

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await coordinator.HandleAsync(
                Request(correlation),
                sink,
                TestContext.Current.CancellationToken));

        Assert.Equal(1, flow.CallCount);
        Assert.Equal(1, sink.DeleteCount);
        Assert.Equal(7, sink.Events.Count);
        Assert.False(correlation.IsDisposed);
    }

    private static CommunityGoogleCallbackRequest Request(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", State()),
                new("code", "4/host-coordinator-code"),
            ],
            Now);

    private static string State() => Encode(0x11);

    private static ProtectedConfigurationSecret Correlation() =>
        ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(Encode(0x44)));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class RecordingFlow(
        CommunityGoogleCallbackCompletionResult result) :
        ICommunityGoogleDecodedCallbackFlow
    {
        internal int CallCount { get; private set; }
        internal ProtectedConfigurationSecret? Reference { get; private set; }

        public ValueTask<CommunityGoogleCallbackCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            Reference = callbackCorrelationReference;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class CancellingFlow(CancellationTokenSource cancellation) :
        ICommunityGoogleDecodedCallbackFlow
    {
        public ValueTask<CommunityGoogleCallbackCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            return ValueTask.FromCanceled<CommunityGoogleCallbackCompletionResult>(
                cancellation.Token);
        }
    }

    private sealed class RecordingSink(bool failOnBody = false) :
        ICommunityGoogleCallbackResponseSink
    {
        internal List<string> Events { get; } = [];
        internal int DeleteCount { get; private set; }

        public void SetStatusCode(int statusCode) =>
            Events.Add($"status:{statusCode}");

        public void SetHeader(string name, string value) =>
            Events.Add($"header:{name}");

        public void DeleteCookie(
            CommunityGoogleCallbackCookieDescriptor deletion)
        {
            Events.Add("delete");
            DeleteCount++;
        }

        public ValueTask WriteBodyAsync(
            ReadOnlyMemory<byte> body,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Events.Add("body");
            return failOnBody
                ? ValueTask.FromException(
                    new InvalidOperationException("Injected body failure."))
                : ValueTask.CompletedTask;
        }
    }
}
