using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.AspNetCore.Http;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationCodeExchangeCompositionTests
{
    private const string ClientId =
        "1234567890-composed-exchange.apps.googleusercontent.com";
    private const string ClientSecret = "GOCSPX-composition-secret";
    private const string KeyId = "google-composition-key";
    private const string RawNonce =
        "QUJDREVGR0hJSktMTU5PUFFSU1RVVldYWVo3ODkwMTI";
    private const string ProviderVerifier =
        "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly string RawState =
        Encode(Enumerable.Repeat((byte)0x41, 32).ToArray());
    private static readonly ProtectedConfigurationReference RegistrationReference =
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            "community/google/composition");

    [Fact]
    public async Task CompleteFakePathVerifiesIdentityAndReusesFreshJwks()
    {
        using var signingKey = RSA.Create(2048);
        var compactToken = Issue(signingKey);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, compactToken)));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        var resolver = new RecordingResolver();
        using var composition = Composition(tokenHandler, jwksHandler, resolver);
        using var request = Request();

        var first = await composition.ExchangeAndVerifyAsync(
            request.Value,
            TestContext.Current.CancellationToken);
        var second = await composition.ExchangeAndVerifyAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Verified, first.Status);
        Assert.Equal(
            CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
            first.VerifiedIdentity!.Issuer);
        Assert.Equal("google-composed-subject", first.VerifiedIdentity.Subject);
        Assert.Equal(first, second);
        Assert.Equal(2, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
        Assert.Equal(
            CommunityGoogleHttpsTokenEndpointTransport.CanonicalTokenEndpoint,
            tokenHandler.LastUri);
        Assert.Equal(
            CommunityGoogleHttpsJwksSource.CanonicalJwksEndpoint,
            jwksHandler.LastUri);
        Assert.Equal(2, resolver.CallCount);
        Assert.All(resolver.ReturnedSecrets, secret => Assert.True(secret.IsDisposed));
    }

    [Fact]
    public async Task SignatureFromUntrustedKeyIsRejected()
    {
        using var trusted = RSA.Create(2048);
        using var attacker = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(attacker))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, trusted)));
        using var composition = Composition(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        using var request = Request();

        var result = await composition.ExchangeAndVerifyAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Rejected, result.Status);
        Assert.Null(result.VerifiedIdentity);
    }

    [Fact]
    public async Task UnavailableJwksReturnsOnlyGenericUnavailable()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    RequestMessage = request,
                }));
        using var composition = Composition(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        using var request = Request();

        var result = await composition.ExchangeAndVerifyAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Unavailable, result.Status);
        Assert.Null(result.VerifiedIdentity);
    }

    [Fact]
    public void HandlerOwnershipIsExplicitAndIdempotent()
    {
        var ownedToken = new RecordingHandler(NeverSend);
        var ownedJwks = new RecordingHandler(NeverSend);
        var owned = Composition(
            ownedToken,
            ownedJwks,
            new RecordingResolver(),
            disposeHandlers: true);
        owned.Dispose();
        owned.Dispose();

        Assert.True(ownedToken.IsDisposed);
        Assert.True(ownedJwks.IsDisposed);

        var borrowedToken = new RecordingHandler(NeverSend);
        var borrowedJwks = new RecordingHandler(NeverSend);
        using (Composition(
            borrowedToken,
            borrowedJwks,
            new RecordingResolver(),
            disposeHandlers: false))
        {
        }

        Assert.False(borrowedToken.IsDisposed);
        Assert.False(borrowedJwks.IsDisposed);
        borrowedToken.Dispose();
        borrowedJwks.Dispose();
    }

    [Fact]
    public void FailedOwnedConstructionDisposesBothHandlers()
    {
        var tokenHandler = new RecordingHandler(NeverSend);
        var jwksHandler = new RecordingHandler(NeverSend);

        Assert.Throws<ArgumentException>(
            () => new CommunityGoogleAuthorizationCodeExchangeComposition(
                tokenHandler,
                jwksHandler,
                new RecordingResolver(),
                RegistrationReference,
                "invalid-client-id",
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(2),
                TimeProvider.System,
                disposeHandlers: true));

        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
    }

    [Fact]
    public async Task DisposedCompositionRejectsBeforeResolutionOrHttp()
    {
        var tokenHandler = new RecordingHandler(NeverSend);
        var jwksHandler = new RecordingHandler(NeverSend);
        var resolver = new RecordingResolver();
        var composition = Composition(tokenHandler, jwksHandler, resolver);
        using var request = Request();
        composition.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await composition.ExchangeAndVerifyAsync(
                request.Value,
                TestContext.Current.CancellationToken));
        Assert.Equal(0, resolver.CallCount);
        Assert.Equal(0, tokenHandler.CallCount);
        Assert.Equal(0, jwksHandler.CallCount);
    }

    [Fact]
    public async Task StoredAttemptCompletesThroughTheVerifiedFakePath()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        var resolver = new RecordingResolver();
        var buffers = new CapturingBufferFactory();
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            resolver,
            bufferFactory: buffers);
        var state = State(consumed: false);

        Assert.True(flow.TryAddAttempt(state, Encoding.ASCII.GetBytes(ProviderVerifier)));
        var result = await flow.CompleteAsync(
            Callback(state, RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, result.Status);
        Assert.Equal("google-composed-subject", result.VerifiedIdentity!.Subject);
        Assert.All(buffers.LastBuffer!, value => Assert.Equal(0, value));
        Assert.Equal(1, resolver.CallCount);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
    }

    [Fact]
    public async Task WrongStateDoesNotConsumeTheExactAttempt()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        var state = State(consumed: false);
        Assert.True(flow.TryAddAttempt(state, Encoding.ASCII.GetBytes(ProviderVerifier)));

        var wrong = await flow.CompleteAsync(
            Callback(
                state,
                Encode(Enumerable.Repeat((byte)0x42, 32).ToArray())),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var exact = await flow.CompleteAsync(
            Callback(state, RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, wrong.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, exact.Status);
        Assert.Equal(1, tokenHandler.CallCount);
    }

    [Fact]
    public async Task CallbackReplayCannotExchangeTwice()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        var state = State(consumed: false);
        Assert.True(flow.TryAddAttempt(state, Encoding.ASCII.GetBytes(ProviderVerifier)));
        var callback = Callback(state, RawState);

        var first = await flow.CompleteAsync(
            callback,
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var replay = await flow.CompleteAsync(
            callback,
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, first.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, replay.Status);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
    }

    [Fact]
    public async Task AccessDeniedConsumesAndClearsWithoutNetwork()
    {
        var tokenHandler = new RecordingHandler(NeverSend);
        var jwksHandler = new RecordingHandler(NeverSend);
        var resolver = new RecordingResolver();
        var buffers = new CapturingBufferFactory();
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            resolver,
            bufferFactory: buffers);
        var state = State(consumed: false);
        Assert.True(flow.TryAddAttempt(state, Encoding.ASCII.GetBytes(ProviderVerifier)));
        var callback = new CommunityGoogleAuthorizationCallback(
            IdentityContractValidator.CurrentVersion,
            state.Id,
            RawState,
            null,
            CommunityGoogleAuthorizationError.AccessDenied);

        var result = await flow.CompleteAsync(
            callback,
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Cancelled, result.Status);
        Assert.Null(result.VerifiedIdentity);
        Assert.All(buffers.LastBuffer!, value => Assert.Equal(0, value));
        Assert.Equal(0, resolver.CallCount);
        Assert.Equal(0, tokenHandler.CallCount);
        Assert.Equal(0, jwksHandler.CallCount);
    }

    [Fact]
    public void FlowDisposalClearsPendingAttemptAndOwnedHandlers()
    {
        var tokenHandler = new RecordingHandler(NeverSend);
        var jwksHandler = new RecordingHandler(NeverSend);
        var buffers = new CapturingBufferFactory();
        var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver(),
            disposeHandlers: true,
            bufferFactory: buffers);
        var state = State(consumed: false);
        Assert.True(flow.TryAddAttempt(state, Encoding.ASCII.GetBytes(ProviderVerifier)));

        flow.Dispose();
        flow.Dispose();

        Assert.All(buffers.LastBuffer!, value => Assert.Equal(0, value));
        Assert.True(tokenHandler.IsDisposed);
        Assert.True(jwksHandler.IsDisposed);
        Assert.Throws<ObjectDisposedException>(
            () => flow.TryAddAttempt(state, Encoding.ASCII.GetBytes(ProviderVerifier)));
    }

    [Fact]
    public async Task DisposedFlowRejectsCallbackBeforeAnyPort()
    {
        var tokenHandler = new RecordingHandler(NeverSend);
        var jwksHandler = new RecordingHandler(NeverSend);
        var resolver = new RecordingResolver();
        var flow = Flow(tokenHandler, jwksHandler, resolver);
        var state = State(consumed: false);
        flow.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await flow.CompleteAsync(
                Callback(state, RawState),
                Now.AddMinutes(1),
                TestContext.Current.CancellationToken));
        Assert.Equal(0, resolver.CallCount);
        Assert.Equal(0, tokenHandler.CallCount);
        Assert.Equal(0, jwksHandler.CallCount);
    }

    [Fact]
    public async Task CorrelatedDecodedQueryCompletesTheVerifiedPath()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        var state = State(consumed: false);
        using var correlation = Correlation(0x61);
        Assert.True(flow.TryAddAttempt(
            state,
            Encoding.ASCII.GetBytes(ProviderVerifier),
            correlation));

        var result = await flow.CompleteDecodedQueryAsync(
            correlation,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, result.Status);
        Assert.Equal("google-composed-subject", result.VerifiedIdentity!.Subject);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
    }

    [Fact]
    public async Task WrongBrowserReferenceDoesNotBlockTheExactCallback()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        var state = State(consumed: false);
        using var exact = Correlation(0x62);
        using var wrong = Correlation(0x63);
        Assert.True(flow.TryAddAttempt(
            state,
            Encoding.ASCII.GetBytes(ProviderVerifier),
            exact));

        var mismatch = await flow.CompleteDecodedQueryAsync(
            wrong,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var verified = await flow.CompleteDecodedQueryAsync(
            exact,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, mismatch.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, verified.Status);
        Assert.Equal(1, tokenHandler.CallCount);
    }

    [Fact]
    public async Task MalformedQueryDoesNotConsumeCorrelationOrAttempt()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        var state = State(consumed: false);
        using var correlation = Correlation(0x64);
        Assert.True(flow.TryAddAttempt(
            state,
            Encoding.ASCII.GetBytes(ProviderVerifier),
            correlation));

        var malformed = await flow.CompleteDecodedQueryAsync(
            correlation,
            [
                new("state", RawState),
                new("scope", "openid"),
            ],
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var verified = await flow.CompleteDecodedQueryAsync(
            correlation,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, malformed.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, verified.Status);
        Assert.Equal(1, tokenHandler.CallCount);
    }

    [Fact]
    public async Task CorrelatedDecodedQueryReplayCannotExchangeTwice()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver());
        var state = State(consumed: false);
        using var correlation = Correlation(0x65);
        Assert.True(flow.TryAddAttempt(
            state,
            Encoding.ASCII.GetBytes(ProviderVerifier),
            correlation));

        var first = await flow.CompleteDecodedQueryAsync(
            correlation,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);
        var replay = await flow.CompleteDecodedQueryAsync(
            correlation,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, first.Status);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Failed, replay.Status);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
    }

    [Fact]
    public async Task PreparedAttemptCompletesWithoutCallerSuppliedProviderProofs()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var flow = Flow(
            tokenHandler,
            jwksHandler,
            new RecordingResolver(),
            entropySource: new PreparationEntropySource(),
            timeProvider: new FixedTimeProvider(Now));
        using var prepared = Assert.IsType<CommunityGoogleAuthorizationPreparationResult>(
            flow.PrepareAttempt(
                new CommunityGoogleAuthorizationPreparationRequest(
                    new Uri("https://identity.keydeck.example/"),
                    ClientId,
                    new Uri("http://127.0.0.1:49152/callback/composed-path"),
                    new PkceChallenge(
                        IdentityContractValidator.CurrentVersion,
                        PkceChallengeMethod.S256,
                        Encode(Enumerable.Repeat((byte)0x55, 32).ToArray())))));

        var result = await flow.CompleteDecodedQueryAsync(
            prepared.CallbackCorrelationReference,
            Query(RawState),
            Now.AddMinutes(1),
            TestContext.Current.CancellationToken);

        Assert.Contains(
            $"state={RawState}",
            prepared.AuthorizationUri.Query,
            StringComparison.Ordinal);
        Assert.Equal(CommunityGoogleCallbackCompletionStatus.Verified, result.Status);
        Assert.Equal("google-composed-subject", result.VerifiedIdentity!.Subject);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
    }

    [Fact]
    public void DisposedFlowRejectsAttemptPreparation()
    {
        var flow = Flow(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new RecordingResolver());
        flow.Dispose();

        Assert.Throws<ObjectDisposedException>(
            () => flow.PrepareAttempt(
                new CommunityGoogleAuthorizationPreparationRequest(
                    new Uri("https://identity.keydeck.example/"),
                    ClientId,
                    new Uri("http://127.0.0.1:49152/callback/composed-path"),
                    new PkceChallenge(
                        IdentityContractValidator.CurrentVersion,
                        PkceChallengeMethod.S256,
                        Encode(Enumerable.Repeat((byte)0x55, 32).ToArray())))));
    }

    [Fact]
    public async Task OwnedHostPreparesAndCompletesTheEntireFakeBrowserPath()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var host = Host(
            tokenHandler,
            jwksHandler,
            new RecordingResolver(),
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        using var prepared = Assert.IsType<CommunityGoogleAuthorizationPreparationResult>(
            host.PrepareAttempt(PreparationRequest()));
        var sink = new HostResponseSink();

        await host.HandleCallbackAsync(
            new CommunityGoogleCallbackRequest(
                prepared.CallbackCorrelationReference,
                Query(RawState),
                Now.AddMinutes(1)),
            sink,
            TestContext.Current.CancellationToken);

        Assert.Equal(200, sink.StatusCode);
        Assert.Equal(1, sink.DeleteCount);
        Assert.Contains("Sign-in complete", sink.Body, StringComparison.Ordinal);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
        Assert.False(prepared.CallbackCorrelationReference.IsDisposed);
    }

    [Fact]
    public async Task DisposedOwnedHostRejectsPreparationAndCallback()
    {
        var host = Host(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new RecordingResolver(),
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        using var correlation = Correlation(0x71);
        host.Dispose();

        Assert.Throws<ObjectDisposedException>(
            () => host.PrepareAttempt(PreparationRequest()));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await host.HandleCallbackAsync(
                new CommunityGoogleCallbackRequest(
                    correlation,
                    Query(RawState),
                    Now),
                new HostResponseSink(),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AspNetHostCompletesPreparedCallbackWithoutRoute()
    {
        using var signingKey = RSA.Create(2048);
        var tokenHandler = new RecordingHandler(
            (request, _) => Task.FromResult(TokenResponse(request, Issue(signingKey))));
        var jwksHandler = new RecordingHandler(
            (request, _) => Task.FromResult(JwksResponse(request, signingKey)));
        using var host = AspNetHost(
            tokenHandler,
            jwksHandler,
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        using var prepared = Assert.IsType<CommunityGoogleAuthorizationPreparationResult>(
            host.PrepareAttempt(PreparationRequest()));
        var context = CallbackContext();

        await host.HandleCallbackAsync(context);

        Assert.Equal(200, context.Response.StatusCode);
        Assert.Single(context.Response.Headers.SetCookie);
        Assert.Equal(1, tokenHandler.CallCount);
        Assert.Equal(1, jwksHandler.CallCount);
        Assert.False(prepared.CallbackCorrelationReference.IsDisposed);
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.ASCII);
        Assert.Equal(
            "Sign-in complete. Return to KeyDeck Studio.",
            await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AspNetHostInvalidRequestWritesGenericFailureWithoutExchange()
    {
        var tokenHandler = new RecordingHandler(NeverSend);
        var jwksHandler = new RecordingHandler(NeverSend);
        using var host = AspNetHost(
            tokenHandler,
            jwksHandler,
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        var context = CallbackContext();
        context.Request.Method = HttpMethods.Post;

        await host.HandleCallbackAsync(context);

        Assert.Equal(400, context.Response.StatusCode);
        Assert.Single(context.Response.Headers.SetCookie);
        Assert.Equal(0, tokenHandler.CallCount);
        Assert.Equal(0, jwksHandler.CallCount);
    }

    [Fact]
    public async Task AspNetHostCancellationWritesNothing()
    {
        using var host = AspNetHost(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        var context = CallbackContext();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        context.RequestAborted = cancellation.Token;

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await host.HandleCallbackAsync(context));

        Assert.False(context.Response.HasStarted);
        Assert.Empty(context.Response.Headers);
    }

    [Fact]
    public void AspNetHostPreparesAndWritesExactStartResponse()
    {
        using var host = AspNetHost(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        var context = new DefaultHttpContext();

        var success = host.PrepareAndWriteStart(PreparationRequest(), context);

        Assert.True(success);
        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.StartsWith(
            CommunityGoogleAuthorizationRequestBuilder.AuthorizationEndpoint.AbsoluteUri,
            context.Response.Headers.Location.ToString(),
            StringComparison.Ordinal);
        Assert.Single(context.Response.Headers.SetCookie);
    }

    [Fact]
    public void AspNetHostFailedPreparationWritesNothing()
    {
        using var host = AspNetHost(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new ThrowingPreparationEntropySource(),
            new FixedTimeProvider(Now));
        var context = new DefaultHttpContext();

        var success = host.PrepareAndWriteStart(PreparationRequest(), context);

        Assert.False(success);
        Assert.Empty(context.Response.Headers);
    }

    [Fact]
    public void AspNetHostCancelledStartWritesNothing()
    {
        using var host = AspNetHost(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        var context = new DefaultHttpContext();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        context.RequestAborted = cancellation.Token;

        Assert.Throws<OperationCanceledException>(
            () => host.PrepareAndWriteStart(PreparationRequest(), context));

        Assert.Empty(context.Response.Headers);
    }

    [Fact]
    public void DisposedAspNetHostRejectsStart()
    {
        var host = AspNetHost(
            new RecordingHandler(NeverSend),
            new RecordingHandler(NeverSend),
            new PreparationEntropySource(),
            new FixedTimeProvider(Now));
        host.Dispose();

        Assert.Throws<ObjectDisposedException>(
            () => host.PrepareAndWriteStart(
                PreparationRequest(),
                new DefaultHttpContext()));
    }

    private static CommunityGoogleAuthorizationCodeExchangeComposition Composition(
        HttpMessageHandler tokenHandler,
        HttpMessageHandler jwksHandler,
        IProtectedConfigurationReferenceResolver resolver,
        bool disposeHandlers = false) =>
        new(
            tokenHandler,
            jwksHandler,
            resolver,
            RegistrationReference,
            ClientId,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(2),
            TimeProvider.System,
            disposeHandlers);

    private static CommunityGoogleAuthorizationCallbackFlowComposition Flow(
        HttpMessageHandler tokenHandler,
        HttpMessageHandler jwksHandler,
        IProtectedConfigurationReferenceResolver resolver,
        bool disposeHandlers = false,
        ICommunityTransientSecretBufferFactory? bufferFactory = null,
        ICommunityGoogleAuthorizationEntropySource? entropySource = null,
        TimeProvider? timeProvider = null) =>
        CommunityGoogleAuthorizationCallbackFlowComposition.Create(
            tokenHandler,
            jwksHandler,
            resolver,
            RegistrationReference,
            ClientId,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(2),
            timeProvider ?? TimeProvider.System,
            disposeHandlers,
            bufferFactory,
            entropySource);

    private static CommunityGoogleAuthorizationHostComposition Host(
        HttpMessageHandler tokenHandler,
        HttpMessageHandler jwksHandler,
        IProtectedConfigurationReferenceResolver resolver,
        ICommunityGoogleAuthorizationEntropySource entropySource,
        TimeProvider timeProvider) =>
        CommunityGoogleAuthorizationHostComposition.Create(
            tokenHandler,
            jwksHandler,
            resolver,
            RegistrationReference,
            ClientId,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(2),
            timeProvider,
            entropySource: entropySource);

    private static CommunityGoogleAspNetAuthorizationHost AspNetHost(
        HttpMessageHandler tokenHandler,
        HttpMessageHandler jwksHandler,
        ICommunityGoogleAuthorizationEntropySource entropySource,
        TimeProvider timeProvider) =>
        CommunityGoogleAspNetAuthorizationHost.Create(
            tokenHandler,
            jwksHandler,
            new RecordingResolver(),
            RegistrationReference,
            ClientId,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(2),
            timeProvider,
            entropySource: entropySource);

    private static DefaultHttpContext CallbackContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Scheme = "https";
        context.Request.Path =
            CommunityGoogleAuthorizationRequestBuilder.CallbackPath;
        context.Request.QueryString =
            new QueryString($"?state={RawState}&code=4/composed-code");
        context.Request.Headers.Cookie =
            $"{CommunityGoogleCallbackCookiePolicy.Name}={Encode(Enumerable.Repeat((byte)0x44, 32).ToArray())}";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static CommunityGoogleAuthorizationPreparationRequest
        PreparationRequest() =>
        new(
            new Uri("https://identity.keydeck.example/"),
            ClientId,
            new Uri("http://127.0.0.1:49152/callback/composed-path"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(Enumerable.Repeat((byte)0x55, 32).ToArray())));

    private static ExchangeRequestLease Request()
    {
        return new ExchangeRequestLease(
            new CommunityGoogleAuthorizationCodeExchangeRequest(
                IdentityContractValidator.CurrentVersion,
                State(consumed: true),
                Secret("4/composed-code"),
                Secret(ProviderVerifier)));
    }

    private static ProviderAuthorizationAttemptState State(bool consumed)
    {
        var id = Guid.NewGuid();
        var expiresAt = Now.AddMinutes(5);
        return new ProviderAuthorizationAttemptState(
            IdentityContractValidator.CurrentVersion,
            id,
            ExternalAuthorizationProvider.Google,
            new Uri("http://127.0.0.1:49152/callback/composed-path"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                ProviderVerifier),
            HashNonce(RawState),
            HashNonce(RawNonce),
            new TransientSecretLease(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                id,
                TransientSecretPurpose.ProviderPkceVerifier,
                Now,
                expiresAt),
            Now,
            expiresAt,
            consumed ? Now : null,
            consumed ? 2 : 1);
    }

    private static CommunityGoogleAuthorizationCallback Callback(
        ProviderAuthorizationAttemptState state,
        string rawState) =>
        new(
            IdentityContractValidator.CurrentVersion,
            state.Id,
            rawState,
            "4/composed-code",
            null);

    private static IReadOnlyList<KeyValuePair<string, string?>> Query(string state) =>
        [
            new("state", state),
            new("code", "4/composed-code"),
        ];

    private static HttpResponseMessage TokenResponse(
        HttpRequestMessage request,
        string idToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["access_token"] = "provider-access-token",
                ["expires_in"] = 3600,
                ["id_token"] = idToken,
                ["token_type"] = "Bearer",
            });
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(body),
        };
        response.Content.Headers.ContentType =
            new MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8",
            };
        return response;
    }

    private static HttpResponseMessage JwksResponse(
        HttpRequestMessage request,
        RSA key)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Jwks(key))),
        };
        response.Content.Headers.ContentType =
            new MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8",
            };
        response.Headers.CacheControl = new CacheControlHeaderValue
        {
            Public = true,
            MaxAge = TimeSpan.FromMinutes(10),
        };
        response.Headers.Age = TimeSpan.Zero;
        return response;
    }

    private static string Issue(RSA signingKey)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["alg"] = "RS256",
                ["kid"] = KeyId,
                ["typ"] = "JWT",
            });
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["iss"] = "https://accounts.google.com",
                ["sub"] = "google-composed-subject",
                ["aud"] = ClientId,
                ["iat"] = Now.AddMinutes(-1).ToUnixTimeSeconds(),
                ["exp"] = Now.AddMinutes(59).ToUnixTimeSeconds(),
                ["nonce"] = RawNonce,
            });
        var signingInput = $"{Encode(header)}.{Encode(payload)}";
        var signature = signingKey.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Encode(signature)}";
    }

    private static string Jwks(RSA key)
    {
        var parameters = key.ExportParameters(false);
        return $$"""
        {"keys":[{
          "kty":"RSA",
          "use":"sig",
          "alg":"RS256",
          "kid":"{{KeyId}}",
          "n":"{{Encode(parameters.Modulus!)}}",
          "e":"{{Encode(parameters.Exponent!)}}"
        }]}
        """;
    }

    private static string HashNonce(string nonce) =>
        Encode(SHA256.HashData(Encoding.ASCII.GetBytes(nonce)));

    private static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes(value));

    private static ProtectedConfigurationSecret Correlation(byte value) =>
        ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(
                Encode(Enumerable.Repeat(value, 32).ToArray())));

    private static byte[] Decode(string value) =>
        Convert.FromBase64String(
            value.Replace('-', '+').Replace('_', '/') + "=");

    private static Task<HttpResponseMessage> NeverSend(
        HttpRequestMessage request,
        CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Must not send.");

    private sealed class ExchangeRequestLease(
        CommunityGoogleAuthorizationCodeExchangeRequest value) : IDisposable
    {
        internal CommunityGoogleAuthorizationCodeExchangeRequest Value { get; } = value;

        public void Dispose()
        {
            Value.AuthorizationCode.Dispose();
            Value.ProviderPkceVerifier.Dispose();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class PreparationEntropySource :
        ICommunityGoogleAuthorizationEntropySource
    {
        private readonly Queue<byte[]> values = new(
            [
                Enumerable.Repeat((byte)0x01, 16).ToArray(),
                Enumerable.Repeat((byte)0x02, 16).ToArray(),
                Decode(RawState),
                Decode(RawNonce),
                Decode(ProviderVerifier),
                Enumerable.Repeat((byte)0x44, 32).ToArray(),
            ]);

        public void Fill(Span<byte> destination)
        {
            var value = values.Dequeue();
            value.CopyTo(destination);
        }
    }

    private sealed class ThrowingPreparationEntropySource :
        ICommunityGoogleAuthorizationEntropySource
    {
        public void Fill(Span<byte> destination) =>
            throw new CryptographicException("Deterministic preparation failure.");
    }

    private sealed class HostResponseSink : ICommunityGoogleCallbackResponseSink
    {
        internal int StatusCode { get; private set; }
        internal int DeleteCount { get; private set; }
        internal string? Body { get; private set; }

        public void SetStatusCode(int statusCode) => StatusCode = statusCode;

        public void SetHeader(string name, string value)
        {
        }

        public void DeleteCookie(
            CommunityGoogleCallbackCookieDescriptor deletion) =>
            DeleteCount++;

        public ValueTask WriteBodyAsync(
            ReadOnlyMemory<byte> body,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Body = Encoding.ASCII.GetString(body.Span);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingResolver : IProtectedConfigurationReferenceResolver
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        internal List<ProtectedConfigurationSecret> ReturnedSecrets { get; } = [];

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(RegistrationReference, reference);
            Interlocked.Increment(ref callCount);
            var secret = ProtectedConfigurationSecret.Create(
                Encoding.UTF8.GetBytes(
                    $$"""{"version":1,"provider":"Google","clientId":"{{ClientId}}","clientSecret":"{{ClientSecret}}"}"""));
            ReturnedSecrets.Add(secret);
            return ValueTask.FromResult<ProtectedConfigurationSecret?>(secret);
        }
    }

    private sealed class CapturingBufferFactory :
        ICommunityTransientSecretBufferFactory
    {
        internal byte[]? LastBuffer { get; private set; }

        public byte[] CreateCopy(ReadOnlySpan<byte> value)
        {
            LastBuffer = value.ToArray();
            return LastBuffer;
        }
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        private int callCount;
        private int disposed;

        internal int CallCount => Volatile.Read(ref callCount);

        internal bool IsDisposed => Volatile.Read(ref disposed) != 0;

        internal Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref callCount);
            LastUri = request.RequestUri;
            return send(request, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            Interlocked.Exchange(ref disposed, 1);
            base.Dispose(disposing);
        }
    }
}
