using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedCallbackRequestAdapterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactBorrowedInputForwardsAndTransfersOwnedResult()
    {
        await using var expected = AuthenticatedSignInCompletionResult.Failed();
        var flow = new RecordingFlow(expected);
        var adapter = new CommunityGoogleAuthenticatedCallbackRequestAdapter(flow);
        using var correlation = Correlation();
        var request = Request(correlation);

        var result = await adapter.CompleteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        Assert.Equal(1, flow.CallCount);
        Assert.Same(correlation, flow.Reference);
        Assert.Same(request.DecodedQuery, flow.Query);
        Assert.Equal(Now, flow.ObservedAt);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task EveryOuterBoundFailsBeforeTheFlow()
    {
        var flow = new RecordingFlow(AuthenticatedSignInCompletionResult.Failed());
        var adapter = new CommunityGoogleAuthenticatedCallbackRequestAdapter(flow);
        using var exact = Correlation();
        using var shortReference =
            ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes("short"));
        using var longReference =
            ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes(
                ReferenceText() + "x"));
        var disposed = Correlation();
        disposed.Dispose();
        CommunityGoogleCallbackRequest[] invalid =
        [
            Request(exact) with { CallbackCorrelationReference = null! },
            Request(shortReference),
            Request(longReference),
            Request(disposed),
            Request(exact) with { DecodedQuery = null! },
            Request(exact) with { DecodedQuery = [new("state", State())] },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new("state", State()),
                    new("code", "value"),
                    new("extra", "value"),
                ],
            },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new("", State()),
                    new("code", "value"),
                ],
            },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new(new string('x', 17), State()),
                    new("code", "value"),
                ],
            },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new(null!, State()),
                    new("code", "value"),
                ],
            },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new("state", null),
                    new("code", "value"),
                ],
            },
            Request(exact) with
            {
                DecodedQuery =
                [
                    new("state", ""),
                    new("code", "value"),
                ],
            },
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
                DecodedQuery =
                [
                    new("state", new string('x', 2048)),
                    new("callback-result", new string('x', 2048)),
                ],
            },
            Request(exact) with { ObservedAt = Now.ToOffset(TimeSpan.FromHours(3)) },
        ];

        foreach (var request in invalid)
        {
            await using var result = await adapter.CompleteAsync(
                request,
                TestContext.Current.CancellationToken);
            Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        }

        Assert.Equal(0, flow.CallCount);
        Assert.False(exact.IsDisposed);
        await flow.DisposeResultAsync();
    }

    [Fact]
    public async Task DependencyFailureIsGenericAndLeavesReferenceBorrowed()
    {
        var adapter = new CommunityGoogleAuthenticatedCallbackRequestAdapter(
            new ThrowingFlow(new InvalidOperationException("Injected failure.")));
        using var correlation = Correlation();

        await using var result = await adapter.CompleteAsync(
            Request(correlation),
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, result.AccessTokenLength);
        Assert.Equal(0, result.RefreshCredentialLength);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task CallerCancellationPropagatesBeforeTheFlow()
    {
        var flow = new RecordingFlow(AuthenticatedSignInCompletionResult.Failed());
        var adapter = new CommunityGoogleAuthenticatedCallbackRequestAdapter(flow);
        using var correlation = Correlation();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await adapter.CompleteAsync(
                Request(correlation),
                cancellation.Token));

        Assert.Equal(0, flow.CallCount);
        Assert.False(correlation.IsDisposed);
        await flow.DisposeResultAsync();
    }

    private static CommunityGoogleCallbackRequest Request(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", State()),
                new("code", "4/authenticated-request-adapter-code"),
            ],
            Now);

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
        AuthenticatedSignInCompletionResult result) :
        ICommunityGoogleDecodedAuthenticatedSignInFlow
    {
        internal int CallCount { get; private set; }
        internal ProtectedConfigurationSecret? Reference { get; private set; }
        internal IReadOnlyList<KeyValuePair<string, string?>>? Query { get; private set; }
        internal DateTimeOffset ObservedAt { get; private set; }

        public ValueTask<AuthenticatedSignInCompletionResult>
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
            ObservedAt = observedAt;
            return ValueTask.FromResult(result);
        }

        internal ValueTask DisposeResultAsync() => result.DisposeAsync();
    }

    private sealed class ThrowingFlow(Exception exception) :
        ICommunityGoogleDecodedAuthenticatedSignInFlow
    {
        public ValueTask<AuthenticatedSignInCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken) =>
            ValueTask.FromException<AuthenticatedSignInCompletionResult>(exception);
    }
}
