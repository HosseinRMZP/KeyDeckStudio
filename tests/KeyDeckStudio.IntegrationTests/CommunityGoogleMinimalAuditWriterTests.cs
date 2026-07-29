using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleMinimalAuditWriterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 23, 45, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task EveryNormalizedCategoryDeliversExactValueOnlyEvent(
        int categoryValue)
    {
        var category = (CommunityGoogleAuditCategory)categoryValue;
        var sink = new Sink();
        var writer = Writer(sink);
        var auditEvent = Event(category);

        var result = await writer.WriteAsync(
            auditEvent,
            TestContext.Current.CancellationToken);

        Assert.Same(CommunityGoogleAuditDeliveryResult.Delivered, result);
        Assert.True(result.IsDelivered);
        Assert.Equal([auditEvent], sink.Events);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public async Task UnknownCategoryOrOutcomeFailsBeforeSink(int value)
    {
        var sink = new Sink();
        var categoryEvent = Event() with
        {
            Category = (CommunityGoogleAuditCategory)value,
        };
        var outcomeEvent = Event() with
        {
            Outcome = (CommunityGoogleAuditOutcome)value,
        };

        Assert.False((await Writer(sink).WriteAsync(
            categoryEvent,
            TestContext.Current.CancellationToken)).IsDelivered);
        Assert.False((await Writer(sink).WriteAsync(
            outcomeEvent,
            TestContext.Current.CancellationToken)).IsDelivered);
        Assert.Empty(sink.Events);
    }

    [Fact]
    public async Task InvalidVersionOrTimeFailsBeforeSink()
    {
        var sink = new Sink();
        var writer = Writer(sink);
        var events = new[]
        {
            Event() with
            {
                Version = IdentityContractValidator.CurrentVersion + 1,
            },
            Event() with { OccurredAtUtc = Now.AddTicks(1) },
            Event() with
            {
                OccurredAtUtc = Now.Subtract(
                    CommunityGoogleMinimalAuditWriter.MaximumEventAge)
                    .AddTicks(-1),
            },
            Event() with
            {
                OccurredAtUtc = Now.ToOffset(TimeSpan.FromHours(3)),
            },
        };

        foreach (var auditEvent in events)
        {
            Assert.False((await writer.WriteAsync(
                auditEvent,
                TestContext.Current.CancellationToken)).IsDelivered);
        }

        Assert.Empty(sink.Events);
    }

    [Fact]
    public async Task SinkFailureReturnsOneGenericUnavailableResult()
    {
        var result = await Writer(new Sink(fail: true)).WriteAsync(
            Event(),
            TestContext.Current.CancellationToken);

        Assert.Same(CommunityGoogleAuditDeliveryResult.Unavailable, result);
        Assert.False(result.IsDelivered);
    }

    [Fact]
    public async Task InternalTimeoutReturnsUnavailableWithoutRetry()
    {
        var sink = new Sink(block: true);

        var result = await Writer(
                sink,
                TimeSpan.FromMilliseconds(20))
            .WriteAsync(Event(), TestContext.Current.CancellationToken);

        Assert.False(result.IsDelivered);
        Assert.Equal(1, sink.Calls);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Writer(new Sink()).WriteAsync(
                Event(),
                cancellation.Token).AsTask());
    }

    [Fact]
    public void ContractHasNoIdentifierOrSensitiveField()
    {
        var properties = typeof(CommunityGoogleAuditEvent)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[]
        {
            "Id",
            "Correlation",
            "Request",
            "Query",
            "Cookie",
            "Code",
            "Token",
            "Email",
            "Secret",
            "Connection",
            "Address",
            "Host",
            "Path",
            "Argument",
        };

        Assert.DoesNotContain(
            properties,
            property => forbidden.Any(
                value => property.Contains(
                    value,
                    StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(
            [
                "Version",
                "Category",
                "Outcome",
                "OccurredAtUtc",
            ],
            properties);
    }

    [Fact]
    public void BoundsAndDiagnosticsAreClosedAndRedacted()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Writer(new Sink(), TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Writer(
                new Sink(),
                CommunityGoogleMinimalAuditWriter.MaximumWriteTimeout
                    .Add(TimeSpan.FromTicks(1))));
        Assert.Equal(
            "CommunityGoogleMinimalAuditWriter { " +
            "Timeout = [BOUNDED], Sink = [REDACTED] }",
            Writer(new Sink()).ToString());
        Assert.Equal(
            "CommunityGoogleAuditEvent { Version = 1, " +
            "Category = ReadinessAdmission, Outcome = Accepted, " +
            "OccurredAtUtc = [REDACTED] }",
            Event().ToString());
        Assert.Equal(
            "CommunityGoogleAuditDeliveryResult { IsDelivered = False, " +
            "Sink = [REDACTED] }",
            CommunityGoogleAuditDeliveryResult.Unavailable.ToString());
    }

    private static CommunityGoogleMinimalAuditWriter Writer(
        Sink sink,
        TimeSpan? timeout = null) =>
        new(
            sink,
            new FixedTimeProvider(Now),
            timeout ?? TimeSpan.FromMilliseconds(100));

    private static CommunityGoogleAuditEvent Event(
        CommunityGoogleAuditCategory category =
            CommunityGoogleAuditCategory.ReadinessAdmission) =>
        new(
            IdentityContractValidator.CurrentVersion,
            category,
            CommunityGoogleAuditOutcome.Accepted,
            Now);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Sink(bool fail = false, bool block = false) :
        ICommunityGoogleAuditSink
    {
        internal List<CommunityGoogleAuditEvent> Events { get; } = [];

        internal int Calls { get; private set; }

        public async ValueTask WriteAsync(
            CommunityGoogleAuditEvent auditEvent,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (fail)
            {
                throw new InvalidOperationException("fake sink failure");
            }

            if (block)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            Events.Add(auditEvent);
        }
    }
}
