using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGooglePreparationAuthenticatedCallbackCompositionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PreparationTransfersCallerOwnedBrowserReference()
    {
        using var expected = PreparationResult();
        var flow = new Flow(expected);
        await using var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);
        var request = PreparationRequest();

        var result = await composition.PrepareAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        Assert.Same(request, flow.PreparationRequest);
        Assert.False(expected.CallbackCorrelationReference.IsDisposed);
        Assert.False(flow.IsDisposed);
    }

    [Fact]
    public async Task CallbackForwardsBorrowedCorrelationAndOwnedResult()
    {
        var flow = new Flow(null);
        await using var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);
        using var correlation = Correlation();
        var request = CallbackRequest(correlation);

        await using var result = await composition.CompleteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSignInCompletionStatus.Failed, result.Status);
        Assert.Same(correlation, flow.Correlation);
        Assert.Same(request.DecodedQuery, flow.Query);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task PreparationAndCallbackAreSerialized()
    {
        using var expected = PreparationResult();
        var flow = new BlockingFlow(expected);
        await using var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);
        using var correlation = Correlation();

        var preparation = composition.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken).AsTask();
        await flow.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var callback = composition.CompleteAsync(
            CallbackRequest(correlation),
            TestContext.Current.CancellationToken).AsTask();

        Assert.False(callback.IsCompleted);
        Assert.Equal(0, flow.CallbackCount);

        flow.Release.TrySetResult();
        Assert.Same(expected, await preparation);
        await using var result = await callback;

        Assert.Equal(1, flow.CallbackCount);
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task DisposalWaitsForActivePreparation()
    {
        using var expected = PreparationResult();
        var flow = new BlockingFlow(expected);
        var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);

        var preparation = composition.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken).AsTask();
        await flow.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var disposal = composition.DisposeAsync().AsTask();

        Assert.False(disposal.IsCompleted);
        Assert.False(flow.IsDisposed);

        flow.Release.TrySetResult();
        Assert.Same(expected, await preparation);
        await disposal;

        Assert.True(flow.IsDisposed);
        Assert.True(composition.IsDisposed);
        Assert.False(expected.CallbackCorrelationReference.IsDisposed);
    }

    [Fact]
    public async Task CallerCancellationStopsBeforeSharedFlow()
    {
        var flow = new Flow(null);
        await using var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await composition.PrepareAsync(
                PreparationRequest(),
                cancellation.Token));

        Assert.Equal(0, flow.PreparationCount);
    }

    [Fact]
    public async Task InvalidPreparationStopsBeforeSharedFlow()
    {
        var flow = new Flow(null);
        await using var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);
        var request = PreparationRequest() with
        {
            PublicOrigin = new Uri("http://identity.example.test/"),
        };

        var result = await composition.PrepareAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal(0, flow.PreparationCount);
    }

    [Fact]
    public async Task PreparationDependencyFailureReturnsMissing()
    {
        var flow = new ThrowingPreparationFlow();
        await using var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);

        var result = await composition.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal(1, flow.PreparationCount);
    }

    [Fact]
    public async Task DisposalIsExactIdempotentAndClosesBothEntries()
    {
        var flow = new Flow(null);
        var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);
        using var correlation = Correlation();

        await composition.DisposeAsync();
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.True(flow.IsDisposed);
        Assert.Equal(1, flow.DisposeCount);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.PrepareAsync(
                PreparationRequest(),
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.CompleteAsync(
                CallbackRequest(correlation),
                TestContext.Current.CancellationToken));
        Assert.False(correlation.IsDisposed);
    }

    [Fact]
    public async Task DisposalFailureStillClosesBothEntries()
    {
        var flow = new ThrowingDisposeFlow();
        var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await composition.DisposeAsync());
        await composition.DisposeAsync();

        Assert.True(composition.IsDisposed);
        Assert.Equal(1, flow.DisposeCount);
    }

    [Fact]
    public async Task DiagnosticsRedactBothSharedEntries()
    {
        var flow = new Flow(null);
        var composition =
            new CommunityGooglePreparationAuthenticatedCallbackComposition(flow);

        var text = composition.ToString();

        Assert.Contains("Preparation = [REDACTED]", text, StringComparison.Ordinal);
        Assert.Contains("Callback = [REDACTED]", text, StringComparison.Ordinal);
        Assert.DoesNotContain(flow.ToString() ?? nameof(Flow), text);
        await composition.DisposeAsync();
    }

    private static CommunityGoogleAuthorizationPreparationRequest
        PreparationRequest() =>
        new(
            new Uri("https://identity.example.test/"),
            "1234567890-preparation.apps.googleusercontent.com",
            new Uri(
                "http://127.0.0.1:49152/callback/preparation-composition"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(0x22)));

    private static CommunityGoogleAuthorizationPreparationResult
        PreparationResult() =>
        new(
            new Uri("https://accounts.google.com/o/oauth2/v2/auth"),
            Correlation(),
            CommunityGoogleCallbackCookiePolicy.CreateWrite(
                Now,
                Now.AddMinutes(5)));

    private static CommunityGoogleCallbackRequest CallbackRequest(
        ProtectedConfigurationSecret correlation) =>
        new(
            correlation,
            [
                new("state", Encode(0x11)),
                new("code", "4/preparation-callback-composition"),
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

    private class Flow(
        CommunityGoogleAuthorizationPreparationResult? preparationResult) :
        ICommunityOwnedGooglePreparationAuthenticatedSignInFlow
    {
        internal int PreparationCount { get; private set; }
        internal int CallbackCount { get; private set; }
        internal int DisposeCount { get; private set; }
        internal bool IsDisposed { get; private set; }
        internal CommunityGoogleAuthorizationPreparationRequest?
            PreparationRequest { get; private set; }
        internal ProtectedConfigurationSecret? Correlation { get; private set; }
        internal IReadOnlyList<KeyValuePair<string, string?>>? Query { get; private set; }

        public virtual ValueTask<CommunityGoogleAuthorizationPreparationResult?>
            PrepareAsync(
                CommunityGoogleAuthorizationPreparationRequest request,
                CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            PreparationCount++;
            PreparationRequest = request;
            return ValueTask.FromResult(preparationResult);
        }

        public virtual ValueTask<AuthenticatedSignInCompletionResult>
            CompleteDecodedQueryAsync(
                ProtectedConfigurationSecret callbackCorrelationReference,
                IReadOnlyList<KeyValuePair<string, string?>> parameters,
                DateTimeOffset observedAt,
                CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            CallbackCount++;
            Correlation = callbackCorrelationReference;
            Query = parameters;
            return ValueTask.FromResult(
                AuthenticatedSignInCompletionResult.Failed());
        }

        public virtual ValueTask DisposeAsync()
        {
            MarkDisposed();
            return ValueTask.CompletedTask;
        }

        protected void MarkDisposed()
        {
            DisposeCount++;
            IsDisposed = true;
        }
    }

    private sealed class ThrowingDisposeFlow : Flow
    {
        internal ThrowingDisposeFlow() : base(null)
        {
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            throw new InvalidOperationException("Injected disposal failure.");
        }
    }

    private sealed class ThrowingPreparationFlow : Flow
    {
        internal ThrowingPreparationFlow() : base(null)
        {
        }

        public override async ValueTask<
            CommunityGoogleAuthorizationPreparationResult?> PrepareAsync(
                CommunityGoogleAuthorizationPreparationRequest request,
                CancellationToken cancellationToken)
        {
            await base.PrepareAsync(request, cancellationToken);
            throw new InvalidOperationException("Injected preparation failure.");
        }
    }

    private sealed class BlockingFlow(
        CommunityGoogleAuthorizationPreparationResult preparationResult) :
        Flow(preparationResult)
    {
        internal TaskCompletionSource Entered { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<
            CommunityGoogleAuthorizationPreparationResult?> PrepareAsync(
                CommunityGoogleAuthorizationPreparationRequest request,
                CancellationToken cancellationToken)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return await base.PrepareAsync(request, cancellationToken);
        }
    }
}
