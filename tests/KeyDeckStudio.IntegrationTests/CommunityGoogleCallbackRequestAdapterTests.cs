using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleCallbackRequestAdapterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactBorrowedInputProducesGenericCompletedResponse()
    {
        var flow = new RecordingFlow(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Verified,
                new ExternalIdentityKey(
                    IdentityContractValidator.CurrentVersion,
                    CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
                    "google-request-adapter-subject")));
        var adapter = new CommunityGoogleCallbackRequestAdapter(flow);
        using var correlation = Correlation();
        var request = Request(correlation);

        var result = await adapter.CompleteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackBrowserOutcome.Completed, result.Outcome);
        Assert.Equal(1, flow.CallCount);
        Assert.Same(correlation, flow.Reference);
        Assert.Same(request.DecodedQuery, flow.Query);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task EveryUnboundedInputFailsBeforeTheFlow()
    {
        var flow = new RecordingFlow(FailedCompletion());
        var adapter = new CommunityGoogleCallbackRequestAdapter(flow);
        using var exact = Correlation();
        using var shortReference =
            ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes("short"));
        var disposed = Correlation();
        disposed.Dispose();
        CommunityGoogleCallbackRequest[] invalid =
        [
            Request(shortReference),
            Request(disposed),
            Request(exact) with { DecodedQuery = [new("state", State())] },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new("state", State()),
                    new("code", new string('x', 2049)),
                ],
            },
            Request(exact) with
            {
                ObservedAt = Now.ToOffset(TimeSpan.FromHours(3)),
            },
        ];

        foreach (var request in invalid)
        {
            var result = await adapter.CompleteAsync(
                request,
                TestContext.Current.CancellationToken);
            Assert.Equal(CommunityGoogleCallbackBrowserOutcome.Failed, result.Outcome);
        }

        Assert.Equal(0, flow.CallCount);
        Assert.False(exact.IsDisposed);
    }

    [Fact]
    public async Task FlowFailureMapsClosedWithoutDisposingBorrowedReference()
    {
        var adapter = new CommunityGoogleCallbackRequestAdapter(
            new ThrowingFlow(new InvalidOperationException("Injected failure.")));
        using var correlation = Correlation();

        var result = await adapter.CompleteAsync(
            Request(correlation),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackBrowserOutcome.Failed, result.Outcome);
        Assert.True(result.CookieDeletion.IsDeletion);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task CallerCancellationPropagatesWithoutCallingTheFlow()
    {
        var flow = new RecordingFlow(FailedCompletion());
        var adapter = new CommunityGoogleCallbackRequestAdapter(flow);
        using var correlation = Correlation();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await adapter.CompleteAsync(
                Request(correlation),
                cancellation.Token));

        Assert.Equal(0, flow.CallCount);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public void DiagnosticsRedactCookieQueryAndTimestamp()
    {
        using var correlation = Correlation();
        var request = Request(correlation);
        var text = request.ToString();

        Assert.DoesNotContain(State(), text, StringComparison.Ordinal);
        Assert.DoesNotContain("4/request-adapter-code", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Now.ToString("O"), text, StringComparison.Ordinal);
        Assert.DoesNotContain(ReferenceText(), text, StringComparison.Ordinal);
    }

    private static CommunityGoogleCallbackRequest Request(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", State()),
                new("code", "4/request-adapter-code"),
            ],
            Now);

    private static CommunityGoogleCallbackCompletionResult FailedCompletion() =>
        new(CommunityGoogleCallbackCompletionStatus.Failed, null);

    private static string State() => Encode(0x11);

    private static string ReferenceText() => Encode(0x44);

    private static ProtectedConfigurationSecret Correlation() =>
        ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(ReferenceText()));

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
        internal IReadOnlyList<KeyValuePair<string, string?>>? Query { get; private set; }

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
            Query = parameters;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class ThrowingFlow(Exception exception) :
        ICommunityGoogleDecodedCallbackFlow
    {
        public ValueTask<CommunityGoogleCallbackCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken) =>
            ValueTask.FromException<CommunityGoogleCallbackCompletionResult>(exception);
    }
}
