using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleCallbackResponseWriterTests
{
    [Theory]
    [InlineData(CommunityGoogleCallbackCompletionStatus.Verified, 200)]
    [InlineData(CommunityGoogleCallbackCompletionStatus.Cancelled, 200)]
    [InlineData(CommunityGoogleCallbackCompletionStatus.Failed, 400)]
    public async Task ExactResponseWritesHeadersDeletionAndBodyInOrder(
        CommunityGoogleCallbackCompletionStatus status,
        int expectedStatusCode)
    {
        var descriptor = Descriptor(status);
        var sink = new RecordingSink();

        await CommunityGoogleCallbackResponseWriter.WriteAsync(
            descriptor,
            sink,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                $"status:{expectedStatusCode}",
                "header:Content-Type:text/plain; charset=utf-8",
                "header:Cache-Control:no-store",
                "header:Referrer-Policy:no-referrer",
                "header:X-Content-Type-Options:nosniff",
                "delete:__Secure-KeyDeckGoogleCorrelation:/identity/google/callback",
                "body",
            ],
            sink.Events);
        Assert.Equal(descriptor.Body, sink.Body);
        Assert.Equal(1, sink.DeleteCount);
    }

    [Fact]
    public async Task InvalidDescriptorMakesNoSinkMutation()
    {
        var valid = Descriptor(CommunityGoogleCallbackCompletionStatus.Failed);
        var sink = new RecordingSink();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await CommunityGoogleCallbackResponseWriter.WriteAsync(
                valid with { CacheControl = "public" },
                sink,
                TestContext.Current.CancellationToken));

        Assert.Empty(sink.Events);
    }

    [Fact]
    public async Task PreCancelledWriteMakesNoSinkMutation()
    {
        var sink = new RecordingSink();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await CommunityGoogleCallbackResponseWriter.WriteAsync(
                Descriptor(CommunityGoogleCallbackCompletionStatus.Failed),
                sink,
                cancellation.Token));

        Assert.Empty(sink.Events);
    }

    [Fact]
    public async Task HeaderFailureStopsWithoutDeletionOrBodyRetry()
    {
        var sink = new RecordingSink(failAtEvent: 3);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await CommunityGoogleCallbackResponseWriter.WriteAsync(
                Descriptor(CommunityGoogleCallbackCompletionStatus.Failed),
                sink,
                TestContext.Current.CancellationToken));

        Assert.Equal(3, sink.Events.Count);
        Assert.Equal(0, sink.DeleteCount);
        Assert.Null(sink.Body);
    }

    [Fact]
    public async Task BodyFailureOccursOnlyAfterOneDeletionAndIsNotRetried()
    {
        var sink = new RecordingSink(failBody: true);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await CommunityGoogleCallbackResponseWriter.WriteAsync(
                Descriptor(CommunityGoogleCallbackCompletionStatus.Failed),
                sink,
                TestContext.Current.CancellationToken));

        Assert.Equal(1, sink.DeleteCount);
        Assert.Equal("body", sink.Events[^1]);
        Assert.Equal(7, sink.Events.Count);
    }

    private static CommunityGoogleCallbackBrowserResponseDescriptor Descriptor(
        CommunityGoogleCallbackCompletionStatus status) =>
        CommunityGoogleCallbackBrowserResponsePolicy.Create(
            new CommunityGoogleCallbackCompletionResult(
                status,
                status == CommunityGoogleCallbackCompletionStatus.Verified
                    ? new ExternalIdentityKey(
                        IdentityContractValidator.CurrentVersion,
                        CommunityGoogleAuthorizationCallbackPolicy
                            .CanonicalGoogleIssuer,
                        "google-response-writer-subject")
                    : null));

    private sealed class RecordingSink(
        int? failAtEvent = null,
        bool failBody = false) : ICommunityGoogleCallbackResponseSink
    {
        internal List<string> Events { get; } = [];
        internal int DeleteCount { get; private set; }
        internal string? Body { get; private set; }

        public void SetStatusCode(int statusCode) =>
            Add($"status:{statusCode}");

        public void SetHeader(string name, string value) =>
            Add($"header:{name}:{value}");

        public void DeleteCookie(
            CommunityGoogleCallbackCookieDescriptor deletion)
        {
            Add($"delete:{deletion.Name}:{deletion.Path}");
            DeleteCount++;
        }

        public ValueTask WriteBodyAsync(
            ReadOnlyMemory<byte> body,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Add("body");
            if (failBody)
            {
                throw new InvalidOperationException("Injected body failure.");
            }

            Body = Encoding.ASCII.GetString(body.Span);
            return ValueTask.CompletedTask;
        }

        private void Add(string value)
        {
            Events.Add(value);
            if (Events.Count == failAtEvent)
            {
                throw new InvalidOperationException("Injected sink failure.");
            }
        }
    }
}
