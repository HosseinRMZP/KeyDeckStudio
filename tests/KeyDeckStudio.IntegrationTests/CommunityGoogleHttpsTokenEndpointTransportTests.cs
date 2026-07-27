using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleHttpsTokenEndpointTransportTests
{
    private const string ClientId =
        "123456789012345678901234567890.apps.googleusercontent.com";
    private const string ClientSecret = "GOCSPX-test_secret~";
    private static readonly ProtectedConfigurationReference RegistrationReference =
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            "community/google/current");

    [Fact]
    public async Task ExactPostUsesResolvedRegistrationAndReturnsOwnedBody()
    {
        var resolver = ValidResolver();
        var handler = new RecordingHandler(
            async (request, cancellationToken) =>
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                Assert.Equal(
                    "code=4%2Ftest%2Bcode" +
                    "&client_id=123456789012345678901234567890.apps.googleusercontent.com" +
                    "&client_secret=GOCSPX-test_secret~" +
                    "&code_verifier=abcdefghijklmnopqrstuvwxyzABCDE_0123456789A" +
                    "&grant_type=authorization_code" +
                    "&redirect_uri=http%3A%2F%2F127.0.0.1%3A49152%2Fcallback%2Frandom-path",
                    body);
                return Success(request);
            });
        using var transport = Transport(handler, resolver);
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommunityGoogleTokenEndpointStatus.Succeeded, result.Status);
        Assert.NotNull(result.ResponseBody);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal(
            CommunityGoogleHttpsTokenEndpointTransport.CanonicalTokenEndpoint,
            handler.Uri);
        Assert.Equal(HttpVersion.Version20, handler.Version);
        Assert.Equal(HttpVersionPolicy.RequestVersionOrLower, handler.VersionPolicy);
        Assert.Equal("application/json", handler.Accept);
        Assert.Equal("application/x-www-form-urlencoded", handler.ContentType);
        Assert.False(handler.HadAuthorization);
        Assert.False(handler.HadCookie);
        Assert.Equal(1, resolver.CallCount);
        Assert.Equal(RegistrationReference, resolver.Reference);
        Assert.True(resolver.ReturnedSecret!.IsDisposed);
        Assert.True(handler.FormContent!.IsCleared);
    }

    [Fact]
    public async Task RegistrationClientIdMismatchFailsBeforeHttp()
    {
        var resolver = ValidResolver(
            clientId: "999999999999999999999999999999.apps.googleusercontent.com");
        var handler = NeverHandler();
        using var transport = Transport(handler, resolver);
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        AssertUnavailable(result);
        Assert.Equal(0, handler.CallCount);
        Assert.True(resolver.ReturnedSecret!.IsDisposed);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, CommunityGoogleTokenEndpointStatus.Rejected)]
    [InlineData(HttpStatusCode.Unauthorized, CommunityGoogleTokenEndpointStatus.Rejected)]
    [InlineData(HttpStatusCode.Forbidden, CommunityGoogleTokenEndpointStatus.Rejected)]
    [InlineData(HttpStatusCode.RequestTimeout, CommunityGoogleTokenEndpointStatus.Unavailable)]
    [InlineData((HttpStatusCode)429, CommunityGoogleTokenEndpointStatus.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, CommunityGoogleTokenEndpointStatus.Unavailable)]
    [InlineData(HttpStatusCode.Found, CommunityGoogleTokenEndpointStatus.Unavailable)]
    public async Task NonSuccessMapsToClosedStatus(
        HttpStatusCode status,
        CommunityGoogleTokenEndpointStatus expected)
    {
        var handler = new RecordingHandler(
            (request, _) => Task.FromResult(
                new HttpResponseMessage(status)
                {
                    RequestMessage = request,
                    Content = new ByteArrayContent(
                        Encoding.UTF8.GetBytes("""{"error":"must-not-be-read"}""")),
                }));
        using var transport = Transport(handler, ValidResolver());
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.ResponseBody);
    }

    [Theory]
    [InlineData(ContentMutation.WrongMediaType)]
    [InlineData(ContentMutation.WrongCharset)]
    [InlineData(ContentMutation.UnexpectedParameter)]
    [InlineData(ContentMutation.ContentEncoding)]
    [InlineData(ContentMutation.Empty)]
    [InlineData(ContentMutation.DeclaredTooLarge)]
    [InlineData(ContentMutation.StreamedTooLarge)]
    public async Task InvalidSuccessContentFailsClosed(ContentMutation mutation)
    {
        var handler = new RecordingHandler(
            (request, _) => Task.FromResult(MutatedSuccess(request, mutation)));
        using var transport = Transport(handler, ValidResolver());
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        AssertUnavailable(result);
    }

    [Fact]
    public async Task ChangedFinalUriFailsClosed()
    {
        var handler = new RecordingHandler(
            (_, _) =>
            {
                var changed =
                    new HttpRequestMessage(HttpMethod.Post, "https://attacker.example/token");
                return Task.FromResult(Success(changed));
            });
        using var transport = Transport(handler, ValidResolver());
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        AssertUnavailable(result);
    }

    [Fact]
    public async Task MissingOrInvalidRegistrationFailsBeforeHttp()
    {
        var missing = new RecordingResolver(
            _ => ValueTask.FromResult<ProtectedConfigurationSecret?>(null));
        var invalid = new RecordingResolver(
            _ => ValueTask.FromResult<ProtectedConfigurationSecret?>(
                ProtectedConfigurationSecret.Create(
                    Encoding.UTF8.GetBytes("""{"version":1}"""))));
        var handler = NeverHandler();
        using var request = Request();
        using var first = Transport(handler, missing);
        using var second = Transport(handler, invalid);

        using var missingResult = await first.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);
        using var invalidResult = await second.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        AssertUnavailable(missingResult);
        AssertUnavailable(invalidResult);
        Assert.Equal(0, handler.CallCount);
        Assert.True(invalid.ReturnedSecret!.IsDisposed);
    }

    [Fact]
    public async Task ResolutionTimeoutReturnsUnavailableAndDisposesLateSecret()
    {
        var resolver = new RecordingResolver(
            async cancellationToken =>
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // Simulate an adapter that completes after observing its timeout.
                }

                return RegistrationPayload(ClientId);
            });
        var handler = NeverHandler();
        using var transport = new CommunityGoogleHttpsTokenEndpointTransport(
            handler,
            resolver,
            RegistrationReference,
            ClientId,
            TimeSpan.FromMilliseconds(20),
            TimeSpan.FromSeconds(2));
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        AssertUnavailable(result);
        await WaitUntilAsync(() => resolver.ReturnedSecret?.IsDisposed == true);
        Assert.True(resolver.ReturnedSecret!.IsDisposed);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task RequestTimeoutCancelsHandlerAndReturnsUnavailable()
    {
        var cancelled =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new RecordingHandler(
            async (_, cancellationToken) =>
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    throw new InvalidOperationException("Unreachable.");
                }
                catch (OperationCanceledException)
                {
                    cancelled.TrySetResult();
                    throw;
                }
            });
        using var transport = new CommunityGoogleHttpsTokenEndpointTransport(
            handler,
            ValidResolver(),
            RegistrationReference,
            ClientId,
            TimeSpan.FromSeconds(1),
            CommunityGoogleHttpsTokenEndpointTransport.MinimumTimeout);
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            CancellationToken.None);

        AssertUnavailable(result);
        await cancelled.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        var entered =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new RecordingHandler(
            async (_, cancellationToken) =>
            {
                entered.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new InvalidOperationException("Unreachable.");
            });
        using var transport = Transport(handler, ValidResolver());
        using var request = Request();
        using var cancellation = new CancellationTokenSource();

        var pending = transport.ExchangeAsync(request.Value, cancellation.Token).AsTask();
        await entered.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
    }

    [Fact]
    public async Task HandlerFailureReturnsGenericUnavailableAndClearsSecrets()
    {
        var resolver = ValidResolver();
        var handler = new RecordingHandler(
            (_, _) => throw new HttpRequestException("Synthetic transport failure."));
        using var transport = Transport(handler, resolver);
        using var request = Request();

        using var result = await transport.ExchangeAsync(
            request.Value,
            TestContext.Current.CancellationToken);

        AssertUnavailable(result);
        Assert.True(resolver.ReturnedSecret!.IsDisposed);
        Assert.True(handler.FormContent!.IsCleared);
    }

    [Fact]
    public void HardenedHandlerDisablesRedirectCookiesAndDecompression()
    {
        using var handler =
            CommunityGoogleHttpsTokenEndpointTransport.CreateHardenedHandler(
                TimeSpan.FromSeconds(2));

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.False(handler.PreAuthenticate);
        Assert.Null(handler.Credentials);
        Assert.Equal(DecompressionMethods.None, handler.AutomaticDecompression);
        Assert.Equal(TimeSpan.FromSeconds(2), handler.ConnectTimeout);
        Assert.Equal(16, handler.MaxResponseHeadersLength);
    }

    [Fact]
    public async Task DisposedTransportRejectsUseBeforeResolutionOrHttp()
    {
        var resolver = ValidResolver();
        var handler = NeverHandler();
        var transport = Transport(handler, resolver);
        using var request = Request();
        transport.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await transport.ExchangeAsync(
                request.Value,
                TestContext.Current.CancellationToken));
        Assert.Equal(0, resolver.CallCount);
        Assert.Equal(0, handler.CallCount);
    }

    private static CommunityGoogleHttpsTokenEndpointTransport Transport(
        HttpMessageHandler handler,
        IProtectedConfigurationReferenceResolver resolver) =>
        new(
            handler,
            resolver,
            RegistrationReference,
            ClientId,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2));

    private static RecordingResolver ValidResolver(string clientId = ClientId) =>
        new(_ => ValueTask.FromResult<ProtectedConfigurationSecret?>(
            RegistrationPayload(clientId)));

    private static ProtectedConfigurationSecret RegistrationPayload(string clientId) =>
        ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                $$"""{"version":1,"provider":"Google","clientId":"{{clientId}}","clientSecret":"{{ClientSecret}}"}"""));

    private static ExchangeRequestLease Request()
    {
        var now = new DateTimeOffset(2026, 7, 27, 8, 0, 0, TimeSpan.Zero);
        var id = Guid.NewGuid();
        var expiresAt = now.AddMinutes(5);
        var state = new ProviderAuthorizationAttemptState(
            IdentityContractValidator.CurrentVersion,
            id,
            ExternalAuthorizationProvider.Google,
            new Uri("http://127.0.0.1:49152/callback/random-path"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A"),
            Encode(0x31),
            Encode(0x32),
            new TransientSecretLease(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                id,
                TransientSecretPurpose.ProviderPkceVerifier,
                now,
                expiresAt),
            now,
            expiresAt,
            now.AddMinutes(1),
            2);
        return new ExchangeRequestLease(
            new CommunityGoogleAuthorizationCodeExchangeRequest(
                IdentityContractValidator.CurrentVersion,
                state,
                Secret("4/test+code"),
                Secret("abcdefghijklmnopqrstuvwxyzABCDE_0123456789A")));
    }

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes(value));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static HttpResponseMessage Success(HttpRequestMessage request)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(
                Encoding.UTF8.GetBytes("""{"id_token":"header.payload.signature"}""")),
        };
        response.Content.Headers.ContentType =
            new MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8",
            };
        return response;
    }

    private static HttpResponseMessage MutatedSuccess(
        HttpRequestMessage request,
        ContentMutation mutation)
    {
        var response = Success(request);
        switch (mutation)
        {
            case ContentMutation.WrongMediaType:
                response.Content.Headers.ContentType =
                    new MediaTypeHeaderValue("text/plain");
                break;
            case ContentMutation.WrongCharset:
                response.Content.Headers.ContentType!.CharSet = "iso-8859-1";
                break;
            case ContentMutation.UnexpectedParameter:
                response.Content.Headers.ContentType!.Parameters.Add(
                    new NameValueHeaderValue("profile", "\"unexpected\""));
                break;
            case ContentMutation.ContentEncoding:
                response.Content.Headers.ContentEncoding.Add("gzip");
                break;
            case ContentMutation.Empty:
                response.Content = new ByteArrayContent([]);
                response.Content.Headers.ContentType =
                    new MediaTypeHeaderValue("application/json");
                break;
            case ContentMutation.DeclaredTooLarge:
                response.Content.Headers.ContentLength =
                    CommunityGoogleHttpsTokenEndpointTransport.MaximumResponseBytes + 1;
                break;
            case ContentMutation.StreamedTooLarge:
                response.Content = new StreamContent(
                    new MemoryStream(
                        new byte[
                            CommunityGoogleHttpsTokenEndpointTransport.MaximumResponseBytes + 1],
                        writable: false));
                response.Content.Headers.ContentType =
                    new MediaTypeHeaderValue("application/json");
                break;
        }

        return response;
    }

    private static RecordingHandler NeverHandler() =>
        new((_, _) => throw new InvalidOperationException("Must not send."));

    private static void AssertUnavailable(CommunityGoogleTokenEndpointResult result)
    {
        Assert.Equal(CommunityGoogleTokenEndpointStatus.Unavailable, result.Status);
        Assert.Null(result.ResponseBody);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 50 && !condition(); attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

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

    private sealed class RecordingResolver(
        Func<CancellationToken, ValueTask<ProtectedConfigurationSecret?>> resolve) :
        IProtectedConfigurationReferenceResolver
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        internal ProtectedConfigurationReference? Reference { get; private set; }

        internal ProtectedConfigurationSecret? ReturnedSecret { get; private set; }

        public async ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref callCount);
            Reference = reference;
            ReturnedSecret = await resolve(cancellationToken);
            return ReturnedSecret;
        }
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        internal HttpMethod? Method { get; private set; }

        internal Uri? Uri { get; private set; }

        internal Version? Version { get; private set; }

        internal HttpVersionPolicy VersionPolicy { get; private set; }

        internal string? Accept { get; private set; }

        internal string? ContentType { get; private set; }

        internal bool HadAuthorization { get; private set; }

        internal bool HadCookie { get; private set; }

        internal CommunityGoogleHttpsTokenEndpointTransport.SensitiveFormContent?
            FormContent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref callCount);
            Method = request.Method;
            Uri = request.RequestUri;
            Version = request.Version;
            VersionPolicy = request.VersionPolicy;
            Accept = request.Headers.Accept.SingleOrDefault()?.MediaType;
            ContentType = request.Content?.Headers.ContentType?.MediaType;
            HadAuthorization = request.Headers.Authorization is not null;
            HadCookie = request.Headers.Contains("Cookie");
            FormContent =
                request.Content as
                    CommunityGoogleHttpsTokenEndpointTransport.SensitiveFormContent;
            return send(request, cancellationToken);
        }
    }

    public enum ContentMutation
    {
        WrongMediaType,
        WrongCharset,
        UnexpectedParameter,
        ContentEncoding,
        Empty,
        DeclaredTooLarge,
        StreamedTooLarge,
    }
}
