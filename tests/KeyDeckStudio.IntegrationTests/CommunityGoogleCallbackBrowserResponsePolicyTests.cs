using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleCallbackBrowserResponsePolicyTests
{
    [Theory]
    [InlineData(
        CommunityGoogleCallbackCompletionStatus.Verified,
        0,
        200)]
    [InlineData(
        CommunityGoogleCallbackCompletionStatus.Cancelled,
        1,
        200)]
    [InlineData(
        CommunityGoogleCallbackCompletionStatus.Failed,
        2,
        400)]
    public void EveryCompletionMapsToOneGenericNoStoreResponse(
        CommunityGoogleCallbackCompletionStatus status,
        int outcome,
        int statusCode)
    {
        var descriptor = CommunityGoogleCallbackBrowserResponsePolicy.Create(
            Completion(status));

        Assert.Equal((CommunityGoogleCallbackBrowserOutcome)outcome, descriptor.Outcome);
        Assert.Equal(statusCode, descriptor.StatusCode);
        Assert.Equal("text/plain; charset=utf-8", descriptor.ContentType);
        Assert.Equal("no-store", descriptor.CacheControl);
        Assert.Equal("no-referrer", descriptor.ReferrerPolicy);
        Assert.Equal("nosniff", descriptor.ContentTypeOptions);
        Assert.InRange(
            descriptor.Body.Length,
            1,
            CommunityGoogleCallbackBrowserResponsePolicy.MaximumBodyLength);
        Assert.True(descriptor.CookieDeletion.IsDeletion);
        CommunityGoogleCallbackBrowserResponsePolicy.Validate(descriptor);
    }

    [Fact]
    public void IdentityAndProviderDetailsNeverReachResponseOrDiagnostics()
    {
        var completion = Completion(CommunityGoogleCallbackCompletionStatus.Verified);
        var descriptor = CommunityGoogleCallbackBrowserResponsePolicy.Create(completion);
        var text = descriptor.ToString();

        Assert.DoesNotContain(
            completion.VerifiedIdentity!.Subject,
            descriptor.Body,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Google", descriptor.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            completion.VerifiedIdentity.Subject,
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(descriptor.Body, text, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidCompletionCannotCreateAResponse()
    {
        Assert.Throws<ArgumentException>(
            () => CommunityGoogleCallbackBrowserResponsePolicy.Create(
                new CommunityGoogleCallbackCompletionResult(
                    CommunityGoogleCallbackCompletionStatus.Verified,
                    null)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CommunityGoogleCallbackBrowserResponsePolicy.Create(
                new CommunityGoogleCallbackCompletionResult(
                    (CommunityGoogleCallbackCompletionStatus)99,
                    null)));
    }

    [Fact]
    public void EveryHostileDescriptorMutationFailsClosed()
    {
        var valid = CommunityGoogleCallbackBrowserResponsePolicy.Create(
            Completion(CommunityGoogleCallbackCompletionStatus.Failed));
        CommunityGoogleCallbackBrowserResponseDescriptor[] invalid =
        [
            valid with { Outcome = CommunityGoogleCallbackBrowserOutcome.Completed },
            valid with { StatusCode = 200 },
            valid with { ContentType = "text/html" },
            valid with { CacheControl = "public" },
            valid with { ReferrerPolicy = "unsafe-url" },
            valid with { ContentTypeOptions = string.Empty },
            valid with { Body = new string('x', 97) },
            valid with { Body = "failure\nprovider detail" },
            valid with
            {
                CookieDeletion =
                    CommunityGoogleCallbackCookiePolicy.CreateWrite(
                        new DateTimeOffset(2026, 7, 27, 12, 0, 0, TimeSpan.Zero),
                        new DateTimeOffset(2026, 7, 27, 12, 5, 0, TimeSpan.Zero)),
            },
        ];

        Assert.All(
            invalid,
            descriptor => Assert.ThrowsAny<ArgumentException>(
                () => CommunityGoogleCallbackBrowserResponsePolicy.Validate(descriptor)));
    }

    private static CommunityGoogleCallbackCompletionResult Completion(
        CommunityGoogleCallbackCompletionStatus status) =>
        new(
            status,
            status == CommunityGoogleCallbackCompletionStatus.Verified
                ? new ExternalIdentityKey(
                    IdentityContractValidator.CurrentVersion,
                    CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
                    "google-browser-response-subject")
                : null);
}
