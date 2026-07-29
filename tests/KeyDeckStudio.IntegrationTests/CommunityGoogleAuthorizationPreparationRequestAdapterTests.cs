using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationPreparationRequestAdapterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 29, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactRequestForwardsAndTransfersBrowserReference()
    {
        using var expected = PreparationResult();
        var flow = new RecordingFlow(expected);
        var adapter =
            new CommunityGoogleAuthorizationPreparationRequestAdapter(flow);
        var request = Request();

        var result = await adapter.PrepareAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        Assert.Same(request, flow.Request);
        Assert.Equal(1, flow.CallCount);
        Assert.False(expected.CallbackCorrelationReference.IsDisposed);
    }

    [Fact]
    public async Task EveryExistingOuterPolicyFailsBeforeFlow()
    {
        var flow = new RecordingFlow(null);
        var adapter =
            new CommunityGoogleAuthorizationPreparationRequestAdapter(flow);
        CommunityGoogleAuthorizationPreparationRequest[] invalid =
        [
            Request() with { PublicOrigin = null! },
            Request() with
            {
                PublicOrigin = new Uri("http://identity.keydeck.example/"),
            },
            Request() with { ClientId = null! },
            Request() with { ClientId = "invalid-client" },
            Request() with { DesktopRedirectUri = null! },
            Request() with
            {
                DesktopRedirectUri =
                    new Uri("https://127.0.0.1:49152/callback/adapter"),
            },
            Request() with { DesktopPkceChallenge = null! },
            Request() with
            {
                DesktopPkceChallenge = new PkceChallenge(
                    IdentityContractValidator.CurrentVersion + 1,
                    PkceChallengeMethod.S256,
                    Encode(0x55)),
            },
            Request() with
            {
                DesktopPkceChallenge = new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    (PkceChallengeMethod)999,
                    Encode(0x55)),
            },
            Request() with
            {
                DesktopPkceChallenge = new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    PkceChallengeMethod.S256,
                    "short"),
            },
        ];

        foreach (var request in invalid)
        {
            Assert.Null(await adapter.PrepareAsync(
                request,
                TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, flow.CallCount);
    }

    [Fact]
    public async Task DependencyFailureReturnsGenericMissingResult()
    {
        var adapter = new CommunityGoogleAuthorizationPreparationRequestAdapter(
            new ThrowingFlow(new InvalidOperationException("Injected failure.")));

        var result = await adapter.PrepareAsync(
            Request(),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    [Fact]
    public async Task CallerCancellationPropagatesBeforeFlow()
    {
        var flow = new RecordingFlow(null);
        var adapter =
            new CommunityGoogleAuthorizationPreparationRequestAdapter(flow);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await adapter.PrepareAsync(
                Request(),
                cancellation.Token));

        Assert.Equal(0, flow.CallCount);
    }

    [Fact]
    public void RequestDiagnosticsRedactEveryInput()
    {
        var request = Request();
        var text = request.ToString();

        Assert.DoesNotContain(request.PublicOrigin.OriginalString, text);
        Assert.DoesNotContain(request.ClientId, text);
        Assert.DoesNotContain(request.DesktopRedirectUri.OriginalString, text);
        Assert.DoesNotContain(request.DesktopPkceChallenge.Value, text);
    }

    private static CommunityGoogleAuthorizationPreparationRequest Request() =>
        new(
            new Uri("https://identity.keydeck.example/"),
            "1234567890-request-adapter.apps.googleusercontent.com",
            new Uri("http://127.0.0.1:49152/callback/request-adapter"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Encode(0x55)));

    private static CommunityGoogleAuthorizationPreparationResult
        PreparationResult() =>
        new(
            new Uri("https://accounts.google.com/o/oauth2/v2/auth"),
            ProtectedConfigurationSecret.Create(
                Encoding.ASCII.GetBytes(Encode(0x44))),
            CommunityGoogleCallbackCookiePolicy.CreateWrite(
                Now,
                Now.AddMinutes(5)));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class RecordingFlow(
        CommunityGoogleAuthorizationPreparationResult? result) :
        ICommunityGoogleAuthorizationAttemptPreparationFlow
    {
        internal int CallCount { get; private set; }
        internal CommunityGoogleAuthorizationPreparationRequest?
            Request { get; private set; }

        public ValueTask<CommunityGoogleAuthorizationPreparationResult?>
            PrepareAsync(
                CommunityGoogleAuthorizationPreparationRequest request,
                CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            Request = request;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class ThrowingFlow(Exception exception) :
        ICommunityGoogleAuthorizationAttemptPreparationFlow
    {
        public ValueTask<CommunityGoogleAuthorizationPreparationResult?>
            PrepareAsync(
                CommunityGoogleAuthorizationPreparationRequest request,
                CancellationToken cancellationToken) =>
            ValueTask.FromException<
                CommunityGoogleAuthorizationPreparationResult?>(exception);
    }
}
