using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedRuntimeStartupLifetimeTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 21, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedConfigurationReference ProviderReference =
        Reference("community/google/runtime-lifetime/registration");
    private static readonly ProtectedConfigurationReference ConnectionReference =
        Reference("community/google/runtime-lifetime/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/google/runtime-lifetime/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/google/runtime-lifetime/refresh-hash");

    [Fact]
    public async Task SuccessfulStartIsOwnedOnceAndDisposedExactly()
    {
        var token = new Handler();
        var jwks = new Handler();
        var factory = HandlerFactory.Returning(token, jwks);
        var lifetime = Lifetime(Configuration(), factory, ValidResolver());

        var first = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);
        var second = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.True(first.IsStarted);
        Assert.Same(first, second);
        Assert.True(lifetime.IsStarted);
        Assert.Equal(["token", "jwks"], factory.Calls);

        await lifetime.DisposeAsync();
        await lifetime.DisposeAsync();

        Assert.True(lifetime.IsClosed);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task ConcurrentStartsCreateOnlyOneHandlerPair()
    {
        var token = new Handler();
        var jwks = new Handler();
        var entered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var factory = new HandlerFactory(
            async cancellationToken =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(cancellationToken);
                return token;
            },
            _ => ValueTask.FromResult<HttpMessageHandler>(jwks));
        var lifetime = Lifetime(Configuration(), factory, ValidResolver());

        var first = lifetime.StartAsync(
            TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var second = lifetime.StartAsync(
            TestContext.Current.CancellationToken).AsTask();
        release.SetResult();

        var results = await Task.WhenAll(first, second);

        Assert.All(results, result => Assert.True(result.IsStarted));
        Assert.Equal(["token", "jwks"], factory.Calls);

        await lifetime.DisposeAsync();
    }

    [Fact]
    public async Task FailedStartClosesLifetimeWithoutLaterFactoryUse()
    {
        var factory = HandlerFactory.Throwing();
        var lifetime = Lifetime(
            new ConfigurationBuilder().Build(),
            factory,
            ValidResolver());

        var first = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);
        var second = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(first.IsStarted);
        Assert.Same(first, second);
        Assert.True(lifetime.IsClosed);
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public async Task DownstreamFailureClosesWithoutDuplicateCreation()
    {
        var token = new Handler();
        var jwks = new Handler();
        var factory = HandlerFactory.Returning(token, jwks);
        var resolver = new Resolver(
            (SigningReference, SigningSecret()),
            (RefreshReference, HashSecret()));
        var lifetime = Lifetime(Configuration(), factory, resolver);

        var first = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);
        var second = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(first.IsStarted);
        Assert.Same(first, second);
        Assert.Equal(["token", "jwks"], factory.Calls);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task DisposalBeforeStartPreventsResourceCreation()
    {
        var factory = HandlerFactory.Throwing();
        var lifetime = Lifetime(Configuration(), factory, ValidResolver());

        await lifetime.DisposeAsync();
        var result = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.True(lifetime.IsClosed);
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public async Task DisposalWaitsForActiveStartThenReleasesComposition()
    {
        var token = new Handler();
        var jwks = new Handler();
        var entered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var factory = new HandlerFactory(
            async cancellationToken =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(cancellationToken);
                return token;
            },
            _ => ValueTask.FromResult<HttpMessageHandler>(jwks));
        var lifetime = Lifetime(Configuration(), factory, ValidResolver());

        var start = lifetime.StartAsync(
            TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var disposal = lifetime.DisposeAsync().AsTask();

        Assert.False(disposal.IsCompleted);
        release.SetResult();
        Assert.True((await start).IsStarted);
        await disposal;

        Assert.True(lifetime.IsClosed);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task CancellationDuringFactoryClosesAndReleasesPartialHandler()
    {
        var token = new Handler();
        using var cancellation = new CancellationTokenSource();
        var factory = new HandlerFactory(
            _ => ValueTask.FromResult<HttpMessageHandler>(token),
            cancellationToken =>
            {
                cancellation.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
                throw new InvalidOperationException("unreachable");
            });
        var lifetime = Lifetime(Configuration(), factory, ValidResolver());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => lifetime.StartAsync(cancellation.Token).AsTask());
        var later = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(later.IsStarted);
        Assert.True(lifetime.IsClosed);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(["token", "jwks"], factory.Calls);
    }

    [Fact]
    public async Task OperationsBeforeStartReturnGenericClosedResults()
    {
        var factory = HandlerFactory.Throwing();
        var lifetime = Lifetime(
            Configuration(),
            factory,
            ValidResolver());
        using var correlation = ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(new string('a', 43)));

        var preparation = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        await using var completion = await lifetime.CompleteAsync(
            CallbackRequest(correlation, "state"),
            TestContext.Current.CancellationToken);

        Assert.Null(preparation);
        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            completion.Status);
        Assert.False(correlation.IsDisposed);
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public async Task StartedPreparationSucceedsAndClosedPreparationDoesNot()
    {
        var token = new Handler();
        var jwks = new Handler();
        var lifetime = Lifetime(
            Configuration(),
            HandlerFactory.Returning(token, jwks),
            ValidResolver());
        Assert.True((await lifetime.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);

        using var prepared = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.NotNull(prepared);
        Assert.False(prepared.CallbackCorrelationReference.IsDisposed);

        await lifetime.DisposeAsync();
        var closed = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.Null(closed);
    }

    [Fact]
    public async Task PreparationUsesStartupBoundOriginAndClientId()
    {
        var configuration = Configuration();
        var lifetime = Lifetime(
            configuration,
            HandlerFactory.Returning(new Handler(), new Handler()),
            ValidResolver());
        await lifetime.StartAsync(TestContext.Current.CancellationToken);
        configuration[
            "KeyDeckStudio:Identity:PublicHttpsOrigin"] =
            "https://mutated.example.test/";
        configuration[
            "KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
            "ExpectedGoogleClientId"] =
            "1234567890-mutated.apps.googleusercontent.com";

        using var prepared = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.NotNull(prepared);
        Assert.Equal(
            "1234567890-runtime-lifetime.apps.googleusercontent.com",
            QueryValue(prepared.AuthorizationUri, "client_id"));
        Assert.Equal(
            "https://identity.example.test/identity/google/callback",
            QueryValue(prepared.AuthorizationUri, "redirect_uri"));
        Assert.DoesNotContain(
            typeof(CommunityGoogleBoundAuthorizationPreparationRequest)
                .GetProperties(),
            property => property.Name is "PublicOrigin" or "ClientId");

        await lifetime.DisposeAsync();
    }

    [Fact]
    public async Task CompletionPreservesBorrowedCorrelationOwnership()
    {
        var token = new Handler();
        var jwks = new Handler();
        var lifetime = Lifetime(
            Configuration(),
            HandlerFactory.Returning(token, jwks),
            ValidResolver());
        await lifetime.StartAsync(TestContext.Current.CancellationToken);
        using var prepared = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);

        await using var completion = await lifetime.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            completion.Status);
        Assert.False(prepared.CallbackCorrelationReference.IsDisposed);
        Assert.Equal(1, token.RequestCount);

        await lifetime.DisposeAsync();
    }

    [Fact]
    public async Task DisposalWaitsForActiveCompletionOperation()
    {
        var token = new BlockingHandler();
        var jwks = new Handler();
        var lifetime = Lifetime(
            Configuration(),
            HandlerFactory.Returning(token, jwks),
            ValidResolver());
        await lifetime.StartAsync(TestContext.Current.CancellationToken);
        using var prepared = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);

        var completion = lifetime.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken).AsTask();
        await token.Entered.Task.WaitAsync(
            TestContext.Current.CancellationToken);
        var disposal = lifetime.DisposeAsync().AsTask();

        Assert.False(disposal.IsCompleted);
        token.Release.SetResult();
        await using var result = await completion;
        await disposal;

        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            result.Status);
        Assert.True(lifetime.IsClosed);
        Assert.False(prepared.CallbackCorrelationReference.IsDisposed);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task ShutdownRequestBeforeStartRejectsResourceCreation()
    {
        var factory = HandlerFactory.Throwing();
        var lifetime = Lifetime(Configuration(), factory, ValidResolver());

        lifetime.RequestShutdown();
        var result = await lifetime.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.True(lifetime.IsShutdownRequested);
        Assert.Empty(factory.Calls);

        await lifetime.DisposeAsync();
        Assert.True(lifetime.IsClosed);
    }

    [Fact]
    public async Task ShutdownRequestRejectsNewWorkWhileActiveWorkDrains()
    {
        var token = new BlockingHandler();
        var jwks = new Handler();
        var lifetime = Lifetime(
            Configuration(),
            HandlerFactory.Returning(token, jwks),
            ValidResolver());
        await lifetime.StartAsync(TestContext.Current.CancellationToken);
        using var prepared = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);

        var active = lifetime.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken).AsTask();
        await token.Entered.Task.WaitAsync(
            TestContext.Current.CancellationToken);

        lifetime.RequestShutdown();
        var disposal = lifetime.DisposeAsync().AsTask();
        var rejectedPreparation = await lifetime.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        await using var rejectedCompletion = await lifetime.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken);

        Assert.Null(rejectedPreparation);
        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            rejectedCompletion.Status);
        Assert.False(disposal.IsCompleted);

        token.Release.SetResult();
        await using var activeResult = await active;
        await disposal;

        Assert.True(lifetime.IsClosed);
        Assert.Equal(1, token.RequestCount);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task HostLifetimeStartsAndStopsOwnedRuntimeExactlyOnce()
    {
        var token = new Handler();
        var jwks = new Handler();
        var host = new CommunityGoogleAuthenticatedRuntimeHostLifetime(
            Lifetime(
                Configuration(),
                HandlerFactory.Returning(token, jwks),
                ValidResolver()));

        var started = await host.StartAsync(
            TestContext.Current.CancellationToken);
        var stopped = await host.StopAsync(
            TestContext.Current.CancellationToken);
        var stoppedAgain = await host.StopAsync(
            TestContext.Current.CancellationToken);

        Assert.True(started.IsStarted);
        Assert.True(stopped.IsStopped);
        Assert.Same(stopped, stoppedAgain);
        Assert.True(host.IsShutdownRequested);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);

        await host.DisposeAsync();
    }

    [Fact]
    public async Task HostLifetimeFailedStartClosesOwnedLifetime()
    {
        var factory = HandlerFactory.Throwing();
        var lifetime = Lifetime(
            new ConfigurationBuilder().Build(),
            factory,
            ValidResolver());
        var host = new CommunityGoogleAuthenticatedRuntimeHostLifetime(
            lifetime);

        var result = await host.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.True(host.IsShutdownRequested);
        Assert.True(lifetime.IsClosed);
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public async Task HostDrainTimeoutRetainsDisposalUntilActiveWorkFinishes()
    {
        var token = new BlockingHandler();
        var jwks = new Handler();
        var host = new CommunityGoogleAuthenticatedRuntimeHostLifetime(
            Lifetime(
                Configuration(),
                HandlerFactory.Returning(token, jwks),
                ValidResolver()),
            TimeSpan.FromMilliseconds(20));
        Assert.True((await host.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);
        using var prepared = await host.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);
        var active = host.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken).AsTask();
        await token.Entered.Task.WaitAsync(
            TestContext.Current.CancellationToken);

        var timedOut = await host.StopAsync(
            TestContext.Current.CancellationToken);
        var rejected = await host.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.False(timedOut.IsStopped);
        Assert.Null(rejected);
        Assert.Equal(0, token.DisposeCount);

        token.Release.SetResult();
        await using var activeResult = await active;
        await host.DisposeAsync();

        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
        Assert.True((await host.StopAsync(
            TestContext.Current.CancellationToken)).IsStopped);
    }

    [Fact]
    public async Task HostStopCancellationDoesNotCancelOwnedDisposal()
    {
        var token = new BlockingHandler();
        var host = new CommunityGoogleAuthenticatedRuntimeHostLifetime(
            Lifetime(
                Configuration(),
                HandlerFactory.Returning(token, new Handler()),
                ValidResolver()));
        await host.StartAsync(TestContext.Current.CancellationToken);
        using var prepared = await host.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);
        var active = host.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken).AsTask();
        await token.Entered.Task.WaitAsync(
            TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.StopAsync(cancellation.Token).AsTask());

        token.Release.SetResult();
        await using var activeResult = await active;
        await host.DisposeAsync();
        Assert.Equal(1, token.DisposeCount);
    }

    [Fact]
    public void HostLifetimeBoundsPolicyAndRedactsDiagnostics()
    {
        var lifetime = Lifetime(
            Configuration(),
            HandlerFactory.Throwing(),
            ValidResolver());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CommunityGoogleAuthenticatedRuntimeHostLifetime(
                lifetime,
                TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CommunityGoogleAuthenticatedRuntimeHostLifetime(
                lifetime,
                CommunityGoogleAuthenticatedRuntimeHostLifetime
                    .MaximumDrainTime + TimeSpan.FromTicks(1)));
        Assert.Equal(
            "CommunityGoogleAuthenticatedRuntimeHostLifetime { " +
            "ShutdownRequested = False, MaximumDrain = [BOUNDED], " +
            "Runtime = [REDACTED] }",
            new CommunityGoogleAuthenticatedRuntimeHostLifetime(
                lifetime).ToString());
        Assert.Equal(
            "CommunityGoogleAuthenticatedRuntimeHostStopResult { " +
            "IsStopped = False, Runtime = [REDACTED] }",
            CommunityGoogleAuthenticatedRuntimeHostStopResult.DrainTimedOut
                .ToString());
    }

    [Fact]
    public async Task ReadinessGateStartsHostOnceAfterExactEvidence()
    {
        var token = new Handler();
        var jwks = new Handler();
        var factory = HandlerFactory.Returning(token, jwks);
        var source = EvidenceSource.Returning(ReadinessEvidence());
        var gated = GatedHost(factory, source);

        var first = gated.StartAsync(
            TestContext.Current.CancellationToken).AsTask();
        var second = gated.StartAsync(
            TestContext.Current.CancellationToken).AsTask();
        var results = await Task.WhenAll(first, second);

        Assert.All(results, result => Assert.True(result.IsStarted));
        Assert.Equal(1, source.Calls);
        Assert.Equal(["token", "jwks"], factory.Calls);

        await gated.DisposeAsync();
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task ReadinessGateBlocksBeforeAnyHandlerCreation()
    {
        var factory = HandlerFactory.Throwing();
        var source = EvidenceSource.Returning(
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence.Unavailable);
        var gated = GatedHost(factory, source);

        var result = await gated.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.Equal(1, source.Calls);
        Assert.Empty(factory.Calls);

        await gated.DisposeAsync();
    }

    [Fact]
    public async Task StopRacingReadinessPreventsRuntimeStart()
    {
        var entered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new EvidenceSource(
            async cancellationToken =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(cancellationToken);
                return ReadinessEvidence();
            });
        var factory = HandlerFactory.Throwing();
        var gated = GatedHost(factory, source);

        var start = gated.StartAsync(
            TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var stop = await gated.StopAsync(
            TestContext.Current.CancellationToken);
        release.SetResult();

        Assert.True(stop.IsStopped);
        Assert.False((await start).IsStarted);
        Assert.True(gated.IsShutdownRequested);
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public async Task ReadinessFailureClosesOwnedHostBeforeRethrow()
    {
        var factory = HandlerFactory.Throwing();
        var gated = GatedHost(
            factory,
            new EvidenceSource(
                _ => throw new InvalidOperationException("fake readiness")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => gated.StartAsync(
                TestContext.Current.CancellationToken).AsTask());
        var later = await gated.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(later.IsStarted);
        Assert.Empty(factory.Calls);
        await gated.DisposeAsync();
    }

    [Fact]
    public async Task ReadinessAndStartupAuditsAreDeliveredAroundConstruction()
    {
        var sink = new AuditSink();
        var factory = HandlerFactory.Returning(new Handler(), new Handler());
        var gated = GatedHost(
            factory,
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);

        var result = await gated.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.True(result.IsStarted);
        Assert.Collection(
            sink.Events,
            auditEvent =>
            {
                Assert.Equal(
                    CommunityGoogleAuditCategory.ReadinessAdmission,
                    auditEvent.Category);
                Assert.Equal(
                    CommunityGoogleAuditOutcome.Accepted,
                    auditEvent.Outcome);
                Assert.Equal(Now, auditEvent.OccurredAtUtc);
            },
            auditEvent =>
            {
                Assert.Equal(
                    CommunityGoogleAuditCategory.RuntimeStartup,
                    auditEvent.Category);
                Assert.Equal(
                    CommunityGoogleAuditOutcome.Accepted,
                    auditEvent.Outcome);
                Assert.Equal(Now, auditEvent.OccurredAtUtc);
            });
        Assert.Equal(["token", "jwks"], factory.Calls);

        await gated.DisposeAsync();
    }

    [Fact]
    public async Task UnavailableReadinessAuditBlocksHandlerCreation()
    {
        var factory = HandlerFactory.Throwing();
        var gated = GatedHost(
            factory,
            EvidenceSource.Returning(ReadinessEvidence()),
            new AuditSink(fail: true));

        var result = await gated.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.Empty(factory.Calls);
        await gated.DisposeAsync();
    }

    [Fact]
    public async Task UnavailableStartupAuditClosesConstructedRuntime()
    {
        var token = new Handler();
        var jwks = new Handler();
        var factory = HandlerFactory.Returning(token, jwks);
        var sink = new AuditSink(failOnCall: 2);
        var gated = GatedHost(
            factory,
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);

        var result = await gated.StartAsync(
            TestContext.Current.CancellationToken);
        var later = await gated.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.False(later.IsStarted);
        Assert.Equal(["token", "jwks"], factory.Calls);
        var readinessAudit = Assert.Single(sink.Events);
        Assert.Equal(
            CommunityGoogleAuditCategory.ReadinessAdmission,
            readinessAudit.Category);
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);

        await gated.DisposeAsync();
        Assert.Equal(1, token.DisposeCount);
        Assert.Equal(1, jwks.DisposeCount);
    }

    [Fact]
    public async Task RejectedStartupIsAuditedAfterOwnedCleanup()
    {
        var token = new Handler();
        var jwks = new Handler();
        var sink = new AuditSink();
        var gated = GatedHost(
            HandlerFactory.Returning(token, jwks),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink,
            new Resolver(
                (SigningReference, SigningSecret()),
                (RefreshReference, HashSecret())));

        var result = await gated.StartAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStarted);
        Assert.Collection(
            sink.Events,
            auditEvent => Assert.Equal(
                CommunityGoogleAuditCategory.ReadinessAdmission,
                auditEvent.Category),
            auditEvent =>
            {
                Assert.Equal(
                    CommunityGoogleAuditCategory.RuntimeStartup,
                    auditEvent.Category);
                Assert.Equal(
                    CommunityGoogleAuditOutcome.Rejected,
                    auditEvent.Outcome);
                Assert.Equal(Now, auditEvent.OccurredAtUtc);
                Assert.Equal(1, token.DisposeCount);
                Assert.Equal(1, jwks.DisposeCount);
            });

        await gated.DisposeAsync();
    }

    [Fact]
    public async Task FailedStartupAuditCannotReplaceOriginalFailure()
    {
        var sink = new AuditSink(failOnCall: 2);
        var gated = GatedHost(
            HandlerFactory.Throwing(),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gated.StartAsync(
                TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("must not run", failure.Message);
        var readinessAudit = Assert.Single(sink.Events);
        Assert.Equal(
            CommunityGoogleAuditCategory.ReadinessAdmission,
            readinessAudit.Category);

        await gated.DisposeAsync();
    }

    [Fact]
    public async Task CancelledStartupIsObservedWithoutCallerToken()
    {
        using var cancellation = new CancellationTokenSource();
        var sink = new AuditSink();
        var factory = new HandlerFactory(
            cancellationToken =>
            {
                cancellation.Cancel();
                return ValueTask.FromCanceled<HttpMessageHandler>(
                    cancellationToken);
            },
            _ => throw new InvalidOperationException("must not run"));
        var gated = GatedHost(
            factory,
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => gated.StartAsync(cancellation.Token).AsTask());

        Assert.Collection(
            sink.Events,
            auditEvent => Assert.Equal(
                CommunityGoogleAuditCategory.ReadinessAdmission,
                auditEvent.Category),
            auditEvent =>
            {
                Assert.Equal(
                    CommunityGoogleAuditCategory.RuntimeStartup,
                    auditEvent.Category);
                Assert.Equal(
                    CommunityGoogleAuditOutcome.Cancelled,
                    auditEvent.Outcome);
            });

        await gated.DisposeAsync();
    }

    [Fact]
    public async Task PreparationAcceptedAndRejectedOutcomesAreAudited()
    {
        var acceptedSink = new AuditSink();
        var accepted = GatedHost(
            HandlerFactory.Returning(new Handler(), new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            acceptedSink);
        Assert.True((await accepted.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);

        using var prepared = await accepted.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.NotNull(prepared);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Accepted,
            acceptedSink.Events[^1].Outcome);
        Assert.Equal(
            CommunityGoogleAuditCategory.AuthorizationPreparation,
            acceptedSink.Events[^1].Category);
        await accepted.DisposeAsync();

        var rejectedSink = new AuditSink();
        var rejected = GatedHost(
            HandlerFactory.Throwing(),
            EvidenceSource.Returning(
                CommunityGoogleAuthenticatedRuntimeReadinessEvidence
                    .Unavailable),
            rejectedSink);
        Assert.False((await rejected.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);

        var missing = await rejected.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.Null(missing);
        var rejectedAudit = Assert.Single(rejectedSink.Events);
        Assert.Equal(
            CommunityGoogleAuditCategory.AuthorizationPreparation,
            rejectedAudit.Category);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Rejected,
            rejectedAudit.Outcome);
        await rejected.DisposeAsync();
    }

    [Fact]
    public async Task PreparationAuditFailureDoesNotDiscardOwnedResult()
    {
        var sink = new AuditSink(failOnCall: 3);
        var gated = GatedHost(
            HandlerFactory.Returning(new Handler(), new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);

        using var prepared = await gated.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);

        Assert.NotNull(prepared);
        Assert.Equal(2, sink.Events.Count);
        await gated.DisposeAsync();
    }

    [Fact]
    public async Task CancelledPreparationIsObservedWithoutCallerToken()
    {
        var sink = new AuditSink();
        var gated = GatedHost(
            HandlerFactory.Returning(new Handler(), new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => gated.PrepareAsync(
                PreparationRequest(),
                cancellation.Token).AsTask());

        Assert.Equal(
            CommunityGoogleAuditCategory.AuthorizationPreparation,
            sink.Events[^1].Category);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Cancelled,
            sink.Events[^1].Outcome);
        await gated.DisposeAsync();
    }

    [Fact]
    public async Task RejectedCallbackIsAuditedWithoutChangingOwnedResult()
    {
        var sink = new AuditSink();
        var gated = GatedHost(
            HandlerFactory.Returning(new Handler(), new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);
        using var prepared = await gated.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);

        await using var completion = await gated.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            AuthenticatedSignInCompletionStatus.Failed,
            completion.Status);
        Assert.Equal(
            CommunityGoogleAuditCategory.CallbackCompletion,
            sink.Events[^1].Category);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Rejected,
            sink.Events[^1].Outcome);
        await gated.DisposeAsync();
    }

    [Fact]
    public async Task CancelledCallbackIsObservedWithoutCallerToken()
    {
        var sink = new AuditSink();
        var gated = GatedHost(
            HandlerFactory.Returning(new Handler(), new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var correlation = ProtectedConfigurationSecret.Create(
            Encoding.ASCII.GetBytes(new string('a', 43)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => gated.CompleteAsync(
                CallbackRequest(
                    correlation,
                    "state"),
                cancellation.Token).AsTask());

        Assert.Equal(
            CommunityGoogleAuditCategory.CallbackCompletion,
            sink.Events[^1].Category);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Cancelled,
            sink.Events[^1].Outcome);
        await gated.DisposeAsync();
    }

    [Fact]
    public async Task SuccessfulShutdownIsAuditedExactlyOnce()
    {
        var sink = new AuditSink();
        var gated = GatedHost(
            HandlerFactory.Returning(new Handler(), new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);

        var first = await gated.StopAsync(
            TestContext.Current.CancellationToken);
        var second = await gated.StopAsync(
            TestContext.Current.CancellationToken);
        await gated.DisposeAsync();

        Assert.True(first.IsStopped);
        Assert.True(second.IsStopped);
        var shutdown = Assert.Single(
            sink.Events,
            auditEvent => auditEvent.Category ==
                CommunityGoogleAuditCategory.RuntimeShutdown);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Accepted,
            shutdown.Outcome);
    }

    [Fact]
    public async Task TimedOutShutdownIsAuditedWithoutAbandoningDisposal()
    {
        var sink = new AuditSink();
        var token = new BlockingHandler();
        var gated = GatedHost(
            HandlerFactory.Returning(token, new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink,
            drainTime: TimeSpan.FromMilliseconds(20));
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);
        using var prepared = await gated.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);
        var active = gated.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken).AsTask();
        await token.Entered.Task.WaitAsync(
            TestContext.Current.CancellationToken);

        var result = await gated.StopAsync(
            TestContext.Current.CancellationToken);

        Assert.False(result.IsStopped);
        var shutdown = Assert.Single(
            sink.Events,
            auditEvent => auditEvent.Category ==
                CommunityGoogleAuditCategory.RuntimeShutdown);
        Assert.Equal(
            CommunityGoogleAuditOutcome.TimedOut,
            shutdown.Outcome);

        token.Release.SetResult();
        await using var completion = await active;
        await gated.DisposeAsync();
        Assert.Single(
            sink.Events,
            auditEvent => auditEvent.Category ==
                CommunityGoogleAuditCategory.RuntimeShutdown);
    }

    [Fact]
    public async Task CancelledShutdownObservationIsAuditedWithoutCallerToken()
    {
        var sink = new AuditSink();
        var token = new BlockingHandler();
        var gated = GatedHost(
            HandlerFactory.Returning(token, new Handler()),
            EvidenceSource.Returning(ReadinessEvidence()),
            sink);
        Assert.True((await gated.StartAsync(
            TestContext.Current.CancellationToken)).IsStarted);
        using var prepared = await gated.PrepareAsync(
            PreparationRequest(),
            TestContext.Current.CancellationToken);
        Assert.NotNull(prepared);
        var active = gated.CompleteAsync(
            CallbackRequest(
                prepared.CallbackCorrelationReference,
                StateFrom(prepared.AuthorizationUri)),
            TestContext.Current.CancellationToken).AsTask();
        await token.Entered.Task.WaitAsync(
            TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => gated.StopAsync(cancellation.Token).AsTask());

        var shutdown = Assert.Single(
            sink.Events,
            auditEvent => auditEvent.Category ==
                CommunityGoogleAuditCategory.RuntimeShutdown);
        Assert.Equal(
            CommunityGoogleAuditOutcome.Cancelled,
            shutdown.Outcome);

        token.Release.SetResult();
        await using var completion = await active;
        await gated.DisposeAsync();
    }

    [Fact]
    public void ReadinessGateRequiresPlanAndRedactsDiagnostics()
    {
        var host = new CommunityGoogleAuthenticatedRuntimeHostLifetime(
            Lifetime(
                Configuration(),
                HandlerFactory.Throwing(),
                ValidResolver()));

        Assert.Throws<ArgumentException>(
            () => new CommunityGoogleReadinessGatedHostLifetime(
                CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled,
                EvidenceSource.Returning(ReadinessEvidence()),
                AuditWriter(new AuditSink()),
                host,
                new FixedTimeProvider(Now)));
        Assert.Equal(
            "CommunityGoogleReadinessGatedHostLifetime { " +
            "ShutdownRequested = False, Readiness = [REDACTED], " +
            "Audit = [REDACTED], Runtime = [REDACTED] }",
            new CommunityGoogleReadinessGatedHostLifetime(
                ActivationPlan(),
                EvidenceSource.Returning(ReadinessEvidence()),
                AuditWriter(new AuditSink()),
                host,
                new FixedTimeProvider(Now)).ToString());
    }

    [Fact]
    public void DiagnosticsExposeNoInputsOrRuntimeDetails()
    {
        var lifetime = Lifetime(
            Configuration(),
            HandlerFactory.Throwing(),
            ValidResolver());

        Assert.Equal(
            "CommunityGoogleAuthenticatedRuntimeStartupLifetime { " +
            "Started = False, Closed = False, ShutdownRequested = False, " +
            "Inputs = [REDACTED], Runtime = [REDACTED] }",
            lifetime.ToString());
        Assert.Equal(
            "CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult " +
            "{ IsStarted = False, Runtime = [REDACTED] }",
            CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult.Closed
                .ToString());
    }

    private static CommunityGoogleAuthenticatedRuntimeStartupLifetime Lifetime(
        IConfiguration configuration,
        HandlerFactory factory,
        Resolver resolver) =>
        new(
            configuration,
            factory,
            new MaterialSource(),
            resolver,
            new TimeSource(),
            new IdSource(),
            new FixedTimeProvider(Now),
            new EntropySource());

    private static CommunityGoogleReadinessGatedHostLifetime GatedHost(
        HandlerFactory factory,
        EvidenceSource source,
        AuditSink? auditSink = null,
        Resolver? resolver = null,
        TimeSpan? drainTime = null) =>
        new(
            ActivationPlan(),
            source,
            AuditWriter(auditSink ?? new AuditSink()),
            new CommunityGoogleAuthenticatedRuntimeHostLifetime(
                Lifetime(
                    Configuration(),
                    factory,
                    resolver ?? ValidResolver()),
                drainTime),
            new FixedTimeProvider(Now));

    private static CommunityGoogleMinimalAuditWriter AuditWriter(
        AuditSink sink) =>
        new(
            sink,
            new FixedTimeProvider(Now),
            TimeSpan.FromMilliseconds(100));

    private static CommunityGoogleAuthenticatedRuntimeActivationPlan
        ActivationPlan()
    {
        var configuration = Configuration();
        var capability =
            CommunityApiIdentityConfigurationLoader.Load(configuration);
        var persistence =
            CommunityIdentityPersistenceIntentConfigurationLoader.Load(
                configuration);
        var activation =
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader.Load(
                configuration);
        return CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
            capability.Configuration,
            persistence.Configuration,
            activation.Intent);
    }

    private static CommunityGoogleAuthenticatedRuntimeReadinessEvidence
        ReadinessEvidence()
    {
        var activation = ActivationPlan().ActivationIntent!;
        return new(
            IdentityContractValidator.CurrentVersion,
            Now,
            Now.AddMinutes(1),
            true,
            true,
            activation.ProviderRegistrationReference,
            activation.ConnectionReference,
            activation.SigningKeyReference,
            activation.RefreshHashKeyReference);
    }

    private static IConfiguration Configuration() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(ConfigurationValues())
            .Build();

    private static CommunityGoogleBoundAuthorizationPreparationRequest
        PreparationRequest() =>
        new(
            new Uri("http://127.0.0.1:49152/callback/runtime-lifetime"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(0x44)));

    private static CommunityGoogleCallbackRequest CallbackRequest(
        ProtectedConfigurationSecret correlation,
        string state) =>
        new(
            correlation,
            [
                new("code", "fake-code"),
                new("state", state),
            ],
            Now);

    private static string StateFrom(Uri authorizationUri)
        => QueryValue(authorizationUri, "state");

    private static string QueryValue(Uri uri, string key)
    {
        var encoded = uri.Query
            .TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .Single(parts => parts[0] == key)[1];
        return Uri.UnescapeDataString(encoded);
    }

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static Dictionary<string, string?> ConfigurationValues() =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["KeyDeckStudio:Identity:Version"] = "1",
            ["KeyDeckStudio:Identity:AccountsEnabled"] = "true",
            ["KeyDeckStudio:Identity:TokenIssuanceEnabled"] = "true",
            ["KeyDeckStudio:Identity:ExternalProviderEnabled"] = "true",
            ["KeyDeckStudio:Identity:AuthorizationCallbacksEnabled"] = "true",
            ["KeyDeckStudio:Identity:SigningKeyReferenceKind"] =
                "ManagedSecretStore",
            ["KeyDeckStudio:Identity:SigningKeyReferenceId"] =
                SigningReference.ReferenceId,
            ["KeyDeckStudio:Identity:ProviderRegistrationReferenceKind"] =
                "ManagedSecretStore",
            ["KeyDeckStudio:Identity:ProviderRegistrationReferenceId"] =
                ProviderReference.ReferenceId,
            ["KeyDeckStudio:Identity:PublicHttpsOrigin"] =
                "https://identity.example.test/",
            ["KeyDeckStudio:IdentityPersistence:Version"] = "1",
            ["KeyDeckStudio:IdentityPersistence:Provider"] = "PostgreSql",
            ["KeyDeckStudio:IdentityPersistence:ConnectionReferenceKind"] =
                "ManagedSecretStore",
            ["KeyDeckStudio:IdentityPersistence:ConnectionReferenceId"] =
                ConnectionReference.ReferenceId,
            ["KeyDeckStudio:IdentityPersistence:CommandTimeoutSeconds"] = "5",
            ["KeyDeckStudio:IdentityPersistence:MaximumPoolSize"] = "10",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:Version"] = "2",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ExpectedGoogleClientId"] =
                "1234567890-runtime-lifetime.apps.googleusercontent.com",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "AccessTokenIssuer"] = "https://identity.example.test/",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "AccessTokenAudience"] = "https://api.example.test/",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "AccessTokenSigningKeyId"] = "signing_key_01",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ProviderRegistrationReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ProviderRegistrationReferenceId"] =
                ProviderReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ConnectionReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ConnectionReferenceId"] = ConnectionReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "SigningKeyReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "SigningKeyReferenceId"] = SigningReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "RefreshHashKeyReferenceKind"] = "ManagedSecretStore",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "RefreshHashKeyReferenceId"] = RefreshReference.ReferenceId,
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "RegistrationResolutionTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "TokenRequestTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "JwksRequestTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "ConnectionResolutionTimeoutMilliseconds"] = "1000",
            ["KeyDeckStudio:GoogleAuthenticatedRuntimeActivation:" +
                "KeyResolutionTimeoutMilliseconds"] = "1000",
        };

    private static Resolver ValidResolver() =>
        new(
            (ProviderReference, RegistrationSecret()),
            (ConnectionReference, ConnectionSecret()),
            (SigningReference, SigningSecret()),
            (RefreshReference, HashSecret()));

    private static ProtectedConfigurationSecret RegistrationSecret() =>
        ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                "{\"version\":1,\"provider\":\"Google\"," +
                "\"clientId\":\"1234567890-runtime-lifetime." +
                "apps.googleusercontent.com\"," +
                "\"clientSecret\":\"GOCSPX-runtime-lifetime-secret\"}"));

    private static ProtectedConfigurationSecret ConnectionSecret() =>
        ProtectedConfigurationSecret.Create(
            Encoding.UTF8.GetBytes(
                "Host=db.example.test;Port=5432;Database=keydeck;" +
                "Username=keydeck_api;Password=not-a-real-secret"));

    private static ProtectedConfigurationSecret SigningSecret()
    {
        using var generated = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var bytes = generated.ExportPkcs8PrivateKey();
        try
        {
            return ProtectedConfigurationSecret.Create(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static ProtectedConfigurationSecret HashSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        try
        {
            return ProtectedConfigurationSecret.Create(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static ProtectedConfigurationReference Reference(string id) =>
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            id);

    private sealed class HandlerFactory(
        Func<CancellationToken, ValueTask<HttpMessageHandler>> createToken,
        Func<CancellationToken, ValueTask<HttpMessageHandler>> createJwks) :
        ICommunityGoogleAuthenticatedRuntimeHandlerFactory
    {
        internal List<string> Calls { get; } = [];

        public ValueTask<HttpMessageHandler> CreateTokenEndpointHandlerAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("token");
            return createToken(cancellationToken);
        }

        public ValueTask<HttpMessageHandler> CreateJwksHandlerAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("jwks");
            return createJwks(cancellationToken);
        }

        internal static HandlerFactory Returning(
            HttpMessageHandler token,
            HttpMessageHandler jwks) =>
            new(
                _ => ValueTask.FromResult(token),
                _ => ValueTask.FromResult(jwks));

        internal static HandlerFactory Throwing() =>
            new(
                _ => throw new InvalidOperationException("must not run"),
                _ => throw new InvalidOperationException("must not run"));
    }

    private class Handler : HttpMessageHandler
    {
        internal int RequestCount { get; private set; }
        internal int DisposeCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class BlockingHandler : Handler
    {
        internal TaskCompletionSource Entered { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Entered.SetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return await base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class MaterialSource :
        ICommunityExternalIdentityRegistrationMaterialSource
    {
        public CommunityExternalIdentityRegistrationMaterial Create() =>
            new(Guid.NewGuid(), Guid.NewGuid());
    }

    private sealed class Resolver(
        params (ProtectedConfigurationReference Reference,
            ProtectedConfigurationSecret Secret)[] values) :
        IProtectedConfigurationReferenceResolver
    {
        private readonly Dictionary<
            ProtectedConfigurationReference,
            ProtectedConfigurationSecret> secrets =
            values.ToDictionary(pair => pair.Reference, pair => pair.Secret);

        public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
            ProtectedConfigurationReference reference,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            secrets.TryGetValue(reference, out var secret);
            return ValueTask.FromResult(secret);
        }
    }

    private sealed class TimeSource : ICommunityAccessTokenTimeSource
    {
        public DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class IdSource : ICommunityAccessTokenIdSource
    {
        public Guid CreateTokenId() => Guid.NewGuid();
    }

    private sealed class EntropySource :
        ICommunityGoogleAuthorizationEntropySource
    {
        private byte next = 1;

        public void Fill(Span<byte> destination)
        {
            destination.Fill(next);
            next++;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class EvidenceSource(
        Func<CancellationToken, ValueTask<
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence>> read) :
        ICommunityGoogleAuthenticatedRuntimeReadinessEvidenceSource
    {
        internal int Calls { get; private set; }

        internal static EvidenceSource Returning(
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence evidence) =>
            new(_ => ValueTask.FromResult(evidence));

        public ValueTask<
            CommunityGoogleAuthenticatedRuntimeReadinessEvidence> ReadAsync(
                CancellationToken cancellationToken)
        {
            Calls++;
            return read(cancellationToken);
        }
    }

    private sealed class AuditSink(
        bool fail = false,
        int? failOnCall = null) :
        ICommunityGoogleAuditSink
    {
        private int calls;

        internal List<CommunityGoogleAuditEvent> Events { get; } = [];

        public ValueTask WriteAsync(
            CommunityGoogleAuditEvent auditEvent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            calls++;
            if (fail || calls == failOnCall)
            {
                throw new InvalidOperationException("fake audit failure");
            }

            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }
}
