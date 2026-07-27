using System.Text;
using KeyDeckStudio.Community.Api;
using Microsoft.AspNetCore.Http;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAspNetAuthorizationStartWriterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExactPreparationWritesRedirectAndCookieThenDisposesSecret()
    {
        var context = new DefaultHttpContext();
        var preparation = Preparation();
        var reference = preparation.CallbackCorrelationReference;

        CommunityGoogleAspNetAuthorizationStartWriter.WriteAndDispose(
            preparation,
            context.Response,
            TestContext.Current.CancellationToken);

        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.Equal(
            preparation.AuthorizationUri.AbsoluteUri,
            context.Response.Headers.Location);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        var cookie = Assert.Single(context.Response.Headers.SetCookie);
        Assert.Contains(
            CommunityGoogleCallbackCookiePolicy.Name,
            cookie,
            StringComparison.Ordinal);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.True(reference.IsDisposed);
        Assert.Throws<ObjectDisposedException>(
            () => preparation.CallbackCorrelationReference);
    }

    [Fact]
    public void CancellationWritesNothingAndDisposesSecret()
    {
        var context = new DefaultHttpContext();
        var preparation = Preparation();
        var reference = preparation.CallbackCorrelationReference;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => CommunityGoogleAspNetAuthorizationStartWriter.WriteAndDispose(
                preparation,
                context.Response,
                cancellation.Token));

        Assert.Empty(context.Response.Headers);
        Assert.True(reference.IsDisposed);
    }

    [Fact]
    public void HostileEndpointWritesNothingAndDisposesSecret()
    {
        var context = new DefaultHttpContext();
        var preparation = Preparation(
            new Uri("https://attacker.example/o/oauth2/v2/auth?redirect_uri=https%3A%2F%2Fidentity.keydeck.example%2Fidentity%2Fgoogle%2Fcallback"));
        var reference = preparation.CallbackCorrelationReference;

        Assert.Throws<ArgumentException>(
            () => CommunityGoogleAspNetAuthorizationStartWriter.WriteAndDispose(
                preparation,
                context.Response,
                TestContext.Current.CancellationToken));

        Assert.Empty(context.Response.Headers);
        Assert.True(reference.IsDisposed);
    }

    [Fact]
    public void CookieDeletionDescriptorIsRejectedBeforeOutput()
    {
        var context = new DefaultHttpContext();
        var preparation = Preparation(
            cookie: CommunityGoogleCallbackCookiePolicy.CreateDeletion());
        var reference = preparation.CallbackCorrelationReference;

        Assert.Throws<ArgumentException>(
            () => CommunityGoogleAspNetAuthorizationStartWriter.WriteAndDispose(
                preparation,
                context.Response,
                TestContext.Current.CancellationToken));

        Assert.Empty(context.Response.Headers);
        Assert.True(reference.IsDisposed);
    }

    private static CommunityGoogleAuthorizationPreparationResult Preparation(
        Uri? authorizationUri = null,
        CommunityGoogleCallbackCookieDescriptor? cookie = null)
    {
        authorizationUri ??= BuildAuthorizationUri();
        return new CommunityGoogleAuthorizationPreparationResult(
            authorizationUri,
            ProtectedConfigurationSecret.Create(
                Encoding.ASCII.GetBytes(Correlation())),
            cookie ?? CommunityGoogleCallbackCookiePolicy.CreateWrite(
                Now,
                Now.AddMinutes(5)));
    }

    private static Uri BuildAuthorizationUri()
    {
        var result = CommunityGoogleAuthorizationRequestBuilder.Build(
            new CommunityGoogleAuthorizationAttempt(
                1,
                new Uri("https://identity.keydeck.example/"),
                "1234567890-start-writer.apps.googleusercontent.com",
                Encode(0x11),
                Encode(0x22),
                new KeyDeckStudio.Identity.PkceChallenge(
                    1,
                    KeyDeckStudio.Identity.PkceChallengeMethod.S256,
                    Encode(0x33))));
        return Assert.IsType<Uri>(result.AuthorizationUri);
    }

    private static string Correlation() => Encode(0x44);

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
