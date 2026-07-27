using System.Text;
using KeyDeckStudio.Community.Api;
using Microsoft.AspNetCore.Http;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAspNetCallbackAdaptersTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExactGetCreatesOwnedRequestWithoutReadingBody()
    {
        var context = Context();
        context.Request.Body = new ThrowingReadStream();

        var success = CommunityGoogleAspNetCallbackRequestReader.TryRead(
            context.Request,
            Now,
            out var lease);

        Assert.True(success);
        using var owned = Assert.IsType<CommunityGoogleAspNetCallbackRequestLease>(
            lease);
        var request = owned.Request;
        Assert.Equal(Now, request.ObservedAt);
        Assert.Equal(2, request.DecodedQuery.Count);
        Assert.Equal(43, request.CallbackCorrelationReference.Length);
        owned.Dispose();
        Assert.True(request.CallbackCorrelationReference.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => owned.Request);
    }

    [Theory]
    [InlineData(InvalidRequest.Post)]
    [InlineData(InvalidRequest.Http)]
    [InlineData(InvalidRequest.Path)]
    [InlineData(InvalidRequest.MissingCookie)]
    [InlineData(InvalidRequest.DuplicateCookie)]
    [InlineData(InvalidRequest.NoncanonicalCookie)]
    [InlineData(InvalidRequest.DuplicateQuery)]
    [InlineData(InvalidRequest.MissingQuery)]
    [InlineData(InvalidRequest.OversizedQuery)]
    [InlineData(InvalidRequest.NonUtc)]
    public void EveryInvalidAspNetRequestFailsWithoutOwnedSecret(
        InvalidRequest invalid)
    {
        var context = Context();
        var observedAt = Now;
        switch (invalid)
        {
            case InvalidRequest.Post:
                context.Request.Method = HttpMethods.Post;
                break;
            case InvalidRequest.Http:
                context.Request.Scheme = "http";
                break;
            case InvalidRequest.Path:
                context.Request.Path = "/identity/google/other";
                break;
            case InvalidRequest.MissingCookie:
                context.Request.Headers.Cookie = string.Empty;
                break;
            case InvalidRequest.DuplicateCookie:
                context.Request.Headers.Cookie =
                    $"{CommunityGoogleCallbackCookiePolicy.Name}={Correlation()}; " +
                    $"{CommunityGoogleCallbackCookiePolicy.Name}={Correlation()}";
                break;
            case InvalidRequest.NoncanonicalCookie:
                context.Request.Headers.Cookie =
                    $"{CommunityGoogleCallbackCookiePolicy.Name}={new string('A', 42)}B";
                break;
            case InvalidRequest.DuplicateQuery:
                context.Request.QueryString =
                    new QueryString($"?state={State()}&state={State()}&code=4/test");
                break;
            case InvalidRequest.MissingQuery:
                context.Request.QueryString = new QueryString($"?state={State()}");
                break;
            case InvalidRequest.OversizedQuery:
                context.Request.QueryString =
                    new QueryString($"?state={State()}&code={new string('x', 2049)}");
                break;
            case InvalidRequest.NonUtc:
                observedAt = Now.ToOffset(TimeSpan.FromHours(3));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(invalid));
        }

        var success = CommunityGoogleAspNetCallbackRequestReader.TryRead(
            context.Request,
            observedAt,
            out var lease);

        Assert.False(success);
        Assert.Null(lease);
    }

    [Fact]
    public async Task ReviewedWriterProducesExactAspNetResponseAndDeletion()
    {
        var context = Context();
        context.Response.Body = new MemoryStream();
        var sink = new CommunityGoogleAspNetCallbackResponseSink(context.Response);
        var descriptor = CommunityGoogleCallbackBrowserResponsePolicy.Create(
            new CommunityGoogleCallbackCompletionResult(
                CommunityGoogleCallbackCompletionStatus.Failed,
                null));

        await CommunityGoogleCallbackResponseWriter.WriteAsync(
            descriptor,
            sink,
            TestContext.Current.CancellationToken);

        Assert.Equal(400, context.Response.StatusCode);
        Assert.Equal("text/plain; charset=utf-8", context.Response.Headers.ContentType);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        Assert.Equal("no-referrer", context.Response.Headers["Referrer-Policy"]);
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        var cookie = Assert.Single(context.Response.Headers.SetCookie);
        Assert.Contains(
            CommunityGoogleCallbackCookiePolicy.Name,
            cookie,
            StringComparison.Ordinal);
        Assert.Contains("path=/identity/google/callback", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.ASCII);
        Assert.Equal(
            descriptor.Body,
            await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AspNetSinkRejectsCookieWriteDescriptor()
    {
        var context = Context();
        var sink = new CommunityGoogleAspNetCallbackResponseSink(context.Response);

        Assert.Throws<ArgumentException>(
            () => sink.DeleteCookie(
                CommunityGoogleCallbackCookiePolicy.CreateWrite(
                    Now,
                    Now.AddMinutes(5))));
        Assert.Equal(0, context.Response.Headers.SetCookie.Count);
    }

    private static DefaultHttpContext Context()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("identity.keydeck.example");
        context.Request.Path =
            CommunityGoogleAuthorizationRequestBuilder.CallbackPath;
        context.Request.QueryString =
            new QueryString($"?state={State()}&code=4/test-code");
        context.Request.Headers.Cookie =
            $"{CommunityGoogleCallbackCookiePolicy.Name}={Correlation()}";
        return context;
    }

    private static string State() => Encode(0x11);

    private static string Correlation() => Encode(0x44);

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class ThrowingReadStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) =>
            throw new InvalidOperationException("Request body must not be read.");
        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }

    public enum InvalidRequest
    {
        Post,
        Http,
        Path,
        MissingCookie,
        DuplicateCookie,
        NoncanonicalCookie,
        DuplicateQuery,
        MissingQuery,
        OversizedQuery,
        NonUtc,
    }
}
