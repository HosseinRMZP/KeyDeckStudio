using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleHttpsJwksSourceTests
{
    private static readonly byte[] Document =
        Encoding.UTF8.GetBytes("""{"keys":[{"kid":"test"}]}""");

    [Fact]
    public async Task ExactHttpsResponseProducesBoundedOwnedResult()
    {
        var handler = new RecordingHandler(
            (request, _) => Task.FromResult(
                Success(request, Document, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(2))));
        using var source = Source(handler);

        var result = await source.FetchAsync(CancellationToken.None);
        var copied = new byte[result.DocumentLength];
        result.CopyDocumentTo(copied);

        Assert.Equal(CommunityGoogleJwksSourceStatus.Succeeded, result.Status);
        Assert.Equal(TimeSpan.FromMinutes(8), result.FreshFor);
        Assert.Equal(Document, copied);
        Assert.Equal(HttpMethod.Get, handler.Method);
        Assert.Equal(CommunityGoogleHttpsJwksSource.CanonicalJwksEndpoint, handler.Uri);
        Assert.Equal(HttpVersion.Version20, handler.Version);
        Assert.Equal(HttpVersionPolicy.RequestVersionOrLower, handler.VersionPolicy);
        Assert.Equal("application/json", handler.Accept);
        Assert.False(handler.HadAuthorization);
        Assert.False(handler.HadCookie);
    }

    [Fact]
    public async Task ExcessiveServerFreshnessIsCappedAtTwentyFourHours()
    {
        var handler = new RecordingHandler(
            (request, _) => Task.FromResult(
                Success(request, Document, TimeSpan.FromHours(72), TimeSpan.Zero)));
        using var source = Source(handler);

        var result = await source.FetchAsync(CancellationToken.None);

        Assert.Equal(CommunityGoogleJwksSourceStatus.Succeeded, result.Status);
        Assert.Equal(CommunityGoogleJwksSnapshotCache.MaximumFreshness, result.FreshFor);
    }

    [Theory]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task NonSuccessIncludingRedirectsFailsClosed(HttpStatusCode status)
    {
        var handler = new RecordingHandler(
            (request, _) =>
            {
                var response = Success(
                    request,
                    Document,
                    TimeSpan.FromMinutes(5),
                    TimeSpan.Zero);
                response.StatusCode = status;
                if ((int)status is >= 300 and <= 399)
                {
                    response.Headers.Location = new Uri("https://attacker.example/jwks");
                }

                return Task.FromResult(response);
            });
        using var source = Source(handler);

        AssertUnavailable(await source.FetchAsync(CancellationToken.None));
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task ChangedFinalUriFailsClosed()
    {
        var handler = new RecordingHandler(
            (_, _) =>
            {
                var finalRequest =
                    new HttpRequestMessage(HttpMethod.Get, "https://attacker.example/jwks");
                return Task.FromResult(
                    Success(
                        finalRequest,
                        Document,
                        TimeSpan.FromMinutes(5),
                        TimeSpan.Zero));
            });
        using var source = Source(handler);

        AssertUnavailable(await source.FetchAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(ContentMutation.WrongMediaType)]
    [InlineData(ContentMutation.WrongCharset)]
    [InlineData(ContentMutation.UnexpectedParameter)]
    [InlineData(ContentMutation.ContentEncoding)]
    [InlineData(ContentMutation.Empty)]
    [InlineData(ContentMutation.DeclaredTooLarge)]
    [InlineData(ContentMutation.StreamedTooLarge)]
    public async Task InvalidContentFailsClosed(ContentMutation mutation)
    {
        var handler = new RecordingHandler(
            (request, _) => Task.FromResult(MutatedContentResponse(request, mutation)));
        using var source = Source(handler);

        AssertUnavailable(await source.FetchAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(CacheMutation.Missing)]
    [InlineData(CacheMutation.NoCache)]
    [InlineData(CacheMutation.NoStore)]
    [InlineData(CacheMutation.Private)]
    [InlineData(CacheMutation.MissingMaxAge)]
    [InlineData(CacheMutation.TooShort)]
    [InlineData(CacheMutation.AgedBelowMinimum)]
    public async Task UnsafeCacheDirectivesFailClosed(CacheMutation mutation)
    {
        var handler = new RecordingHandler(
            (request, _) => Task.FromResult(MutatedCacheResponse(request, mutation)));
        using var source = Source(handler);

        AssertUnavailable(await source.FetchAsync(CancellationToken.None));
    }

    [Fact]
    public async Task InternalTimeoutCancelsHandlerAndReturnsUnavailable()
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
        using var source = new CommunityGoogleHttpsJwksSource(
            handler,
            CommunityGoogleHttpsJwksSource.MinimumTimeout);

        var result = await source.FetchAsync(CancellationToken.None);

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
        using var source = Source(handler);
        using var cancellation = new CancellationTokenSource();

        var pending = source.FetchAsync(cancellation.Token).AsTask();
        await entered.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
    }

    [Fact]
    public async Task HandlerFailureReturnsGenericUnavailable()
    {
        var handler = new RecordingHandler(
            (_, _) => throw new HttpRequestException("Synthetic transport failure."));
        using var source = Source(handler);

        AssertUnavailable(await source.FetchAsync(CancellationToken.None));
    }

    [Fact]
    public void HardenedDefaultHandlerDisablesRedirectCookiesAndDecompression()
    {
        using var handler = CommunityGoogleHttpsJwksSource.CreateHardenedHandler(
            TimeSpan.FromSeconds(2));

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.False(handler.PreAuthenticate);
        Assert.Null(handler.Credentials);
        Assert.Equal(DecompressionMethods.None, handler.AutomaticDecompression);
        Assert.Equal(TimeSpan.FromSeconds(2), handler.ConnectTimeout);
        Assert.Equal(16, handler.MaxResponseHeadersLength);
    }

    [Theory]
    [InlineData(99)]
    [InlineData(10_001)]
    public void InvalidTimeoutIsRejected(int milliseconds)
    {
        using var handler = new RecordingHandler(
            (_, _) => throw new InvalidOperationException("Must not send."));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CommunityGoogleHttpsJwksSource(
                handler,
                TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Fact]
    public async Task DisposedSourceRejectsUseBeforeHandlerCall()
    {
        var handler = new RecordingHandler(
            (_, _) => throw new InvalidOperationException("Must not send."));
        var source = Source(handler);
        source.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await source.FetchAsync(CancellationToken.None));
        Assert.Equal(0, handler.CallCount);
    }

    private static CommunityGoogleHttpsJwksSource Source(HttpMessageHandler handler) =>
        new(handler, TimeSpan.FromSeconds(2));

    private static HttpResponseMessage Success(
        HttpRequestMessage request,
        byte[] body,
        TimeSpan maxAge,
        TimeSpan age)
    {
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
        response.Headers.CacheControl = new CacheControlHeaderValue
        {
            Public = true,
            MaxAge = maxAge,
        };
        response.Headers.Age = age;
        return response;
    }

    private static HttpResponseMessage MutatedContentResponse(
        HttpRequestMessage request,
        ContentMutation mutation)
    {
        var response = Success(
            request,
            Document,
            TimeSpan.FromMinutes(5),
            TimeSpan.Zero);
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
                    CommunityGoogleHttpsJwksSource.MaximumResponseBytes + 1;
                break;
            case ContentMutation.StreamedTooLarge:
                response.Content = new StreamContent(
                    new MemoryStream(
                        new byte[CommunityGoogleHttpsJwksSource.MaximumResponseBytes + 1],
                        writable: false));
                response.Content.Headers.ContentType =
                    new MediaTypeHeaderValue("application/json");
                break;
        }

        return response;
    }

    private static HttpResponseMessage MutatedCacheResponse(
        HttpRequestMessage request,
        CacheMutation mutation)
    {
        var response = Success(
            request,
            Document,
            TimeSpan.FromMinutes(5),
            TimeSpan.Zero);
        switch (mutation)
        {
            case CacheMutation.Missing:
                response.Headers.CacheControl = null;
                break;
            case CacheMutation.NoCache:
                response.Headers.CacheControl!.NoCache = true;
                break;
            case CacheMutation.NoStore:
                response.Headers.CacheControl!.NoStore = true;
                break;
            case CacheMutation.Private:
                response.Headers.CacheControl!.Private = true;
                break;
            case CacheMutation.MissingMaxAge:
                response.Headers.CacheControl!.MaxAge = null;
                break;
            case CacheMutation.TooShort:
                response.Headers.CacheControl!.MaxAge = TimeSpan.FromSeconds(59);
                break;
            case CacheMutation.AgedBelowMinimum:
                response.Headers.Age = TimeSpan.FromMinutes(4).Add(TimeSpan.FromSeconds(1));
                break;
        }

        return response;
    }

    private static void AssertUnavailable(CommunityGoogleJwksSourceResult result)
    {
        Assert.Equal(CommunityGoogleJwksSourceStatus.Unavailable, result.Status);
        Assert.Equal(0, result.DocumentLength);
        Assert.Equal(TimeSpan.Zero, result.FreshFor);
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

        internal bool HadAuthorization { get; private set; }

        internal bool HadCookie { get; private set; }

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
            HadAuthorization = request.Headers.Authorization is not null;
            HadCookie = request.Headers.Contains("Cookie");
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

    public enum CacheMutation
    {
        Missing,
        NoCache,
        NoStore,
        Private,
        MissingMaxAge,
        TooShort,
        AgedBelowMinimum,
    }
}
