using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedCallbackRequestCompositionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactRequestTransfersResultAndKeepsCorrelationBorrowed()
    {
        await using var expected = AuthenticatedSignInCompletionResult.Failed();
        var flow = new OwnedRecordingFlow(expected);
        await using var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);
        using var correlation = Correlation();
        var request = Request(correlation);

        var result = await composition.CompleteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        Assert.Same(correlation, flow.Reference);
        Assert.Same(request.DecodedQuery, flow.Query);
        Assert.False(correlation.IsDisposed);
        Assert.False(flow.IsDisposed);
    }

    [Fact]
    public async Task InvalidRequestFailsBeforeOwnedFlow()
    {
        var flow = new OwnedRecordingFlow(
            AuthenticatedSignInCompletionResult.Failed());
        await using var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);
        using var correlation = Correlation();

        await using var result = await composition.CompleteAsync(
            Request(correlation) with
            {
                ObservedAt = Now.ToOffset(TimeSpan.FromHours(3)),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Equal(0, flow.CallCount);
        Assert.False(correlation.IsDisposed);
        await flow.DisposeResultAsync();
    }

    [Fact]
    public async Task DisposalIsExactIdempotentAndClosesLaterCalls()
    {
        var flow = new OwnedRecordingFlow(
            AuthenticatedSignInCompletionResult.Failed());
        var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);
        using var correlation = Correlation();

        await composition.DisposeAsync();
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(flow.IsDisposed);
        Assert.Equal(1, flow.DisposeCount);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.CompleteAsync(
                Request(correlation),
                TestContext.Current.CancellationToken));
        Assert.False(correlation.IsDisposed);
        await flow.DisposeResultAsync();
    }

    [Fact]
    public async Task DisposalWaitsForActiveCompletion()
    {
        await using var expected = AuthenticatedSignInCompletionResult.Failed();
        var flow = new BlockingOwnedFlow(expected);
        var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);
        using var correlation = Correlation();

        var completion = composition.CompleteAsync(
            Request(correlation),
            TestContext.Current.CancellationToken).AsTask();
        await flow.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var disposal = composition.DisposeAsync().AsTask();

        Assert.False(disposal.IsCompleted);
        Assert.False(flow.IsDisposed);

        flow.Release.TrySetResult();
        Assert.Same(expected, await completion);
        await disposal;

        Assert.True(flow.IsDisposed);
        Assert.True(composition.IsDisposed);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task CallerCancellationStopsBeforeOwnedFlow()
    {
        var flow = new OwnedRecordingFlow(
            AuthenticatedSignInCompletionResult.Failed());
        await using var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);
        using var correlation = Correlation();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await composition.CompleteAsync(
                Request(correlation),
                cancellation.Token));

        Assert.Equal(0, flow.CallCount);
        Assert.False(correlation.IsDisposed);
        await flow.DisposeResultAsync();
    }

    [Fact]
    public async Task DisposalFailureStillClosesAndReleasesOwnedReference()
    {
        var flow = new ThrowingDisposeFlow();
        var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await composition.DisposeAsync());
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.Equal(1, flow.DisposeCount);
    }

    [Fact]
    public async Task DiagnosticsRedactOwnedFlow()
    {
        var flow = new OwnedRecordingFlow(
            AuthenticatedSignInCompletionResult.Failed());
        var composition =
            new CommunityGoogleAuthenticatedCallbackRequestComposition(flow);

        var text = composition.ToString();

        Assert.DoesNotContain(
            flow.ToString() ?? nameof(OwnedRecordingFlow),
            text,
            StringComparison.Ordinal);
        Assert.Contains("Flow = [REDACTED]", text, StringComparison.Ordinal);
        await composition.DisposeAsync();
        await flow.DisposeResultAsync();
    }

    private static CommunityGoogleCallbackRequest Request(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", Encode(0x11)),
                new("code", "4/owned-request-composition-code"),
            ],
            Now);

    private static ProtectedConfigurationSecret Correlation() =>
        ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(Encode(0x44)));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class OwnedRecordingFlow(
        AuthenticatedSignInCompletionResult result) :
        ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow
    {
        internal int CallCount { get; private set; }
        internal int DisposeCount { get; private set; }
        internal bool IsDisposed { get; private set; }
        internal ProtectedConfigurationSecret? Reference { get; private set; }
        internal IReadOnlyList<KeyValuePair<string, string?>>? Query { get; private set; }

        public ValueTask<AuthenticatedSignInCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            Reference = callbackCorrelationReference;
            Query = parameters;
            return ValueTask.FromResult(result);
        }

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }

        internal ValueTask DisposeResultAsync() => result.DisposeAsync();
    }

    private sealed class BlockingOwnedFlow(
        AuthenticatedSignInCompletionResult result) :
        ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow
    {
        internal TaskCompletionSource Entered { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool IsDisposed { get; private set; }

        public async ValueTask<AuthenticatedSignInCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Entered.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return result;
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ThrowingDisposeFlow :
        ICommunityOwnedGoogleDecodedAuthenticatedSignInFlow
    {
        internal int DisposeCount { get; private set; }

        public ValueTask<AuthenticatedSignInCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken) =>
            ValueTask.FromResult(AuthenticatedSignInCompletionResult.Failed());

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.FromException(
                new InvalidOperationException("Injected disposal failure."));
        }
    }
}
