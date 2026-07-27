using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed browser-visible callback outcomes with no identity data.</summary>
internal enum CommunityGoogleCallbackBrowserOutcome
{
    Completed = 0,
    Cancelled = 1,
    Failed = 2,
}

/// <summary>
/// Framework-neutral, bounded callback response metadata with no HTTP behavior.
/// </summary>
internal sealed record CommunityGoogleCallbackBrowserResponseDescriptor(
    CommunityGoogleCallbackBrowserOutcome Outcome,
    int StatusCode,
    string ContentType,
    string CacheControl,
    string ReferrerPolicy,
    string ContentTypeOptions,
    string Body,
    CommunityGoogleCallbackCookieDescriptor CookieDeletion)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleCallbackBrowserResponseDescriptor)} {{ " +
        $"Outcome = {Outcome}, StatusCode = {StatusCode}, Headers = [FIXED], " +
        $"Body = [FIXED], CookieDeletion = [FIXED] }}";
}

/// <summary>Maps verified callback completion to exact generic browser responses.</summary>
internal static class CommunityGoogleCallbackBrowserResponsePolicy
{
    internal const string ContentType = "text/plain; charset=utf-8";
    internal const string CacheControl = "no-store";
    internal const string ReferrerPolicy = "no-referrer";
    internal const string ContentTypeOptions = "nosniff";
    internal const int MaximumBodyLength = 96;

    internal static CommunityGoogleCallbackBrowserResponseDescriptor Create(
        CommunityGoogleCallbackCompletionResult completion)
    {
        ValidateCompletion(completion);
        var descriptor = completion.Status switch
        {
            CommunityGoogleCallbackCompletionStatus.Verified =>
                Exact(
                    CommunityGoogleCallbackBrowserOutcome.Completed,
                    200,
                    "Sign-in complete. Return to KeyDeck Studio."),
            CommunityGoogleCallbackCompletionStatus.Cancelled =>
                Exact(
                    CommunityGoogleCallbackBrowserOutcome.Cancelled,
                    200,
                    "Sign-in was cancelled. Return to KeyDeck Studio."),
            CommunityGoogleCallbackCompletionStatus.Failed =>
                Exact(
                    CommunityGoogleCallbackBrowserOutcome.Failed,
                    400,
                    "Sign-in could not be completed. Return to KeyDeck Studio."),
            _ => throw new ArgumentOutOfRangeException(
                nameof(completion),
                "Unknown callback completion status."),
        };
        Validate(descriptor);
        return descriptor;
    }

    private static void ValidateCompletion(
        CommunityGoogleCallbackCompletionResult completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (!Enum.IsDefined(completion.Status))
        {
            throw new ArgumentOutOfRangeException(
                nameof(completion),
                "Unknown callback completion status.");
        }

        var mustHaveIdentity =
            completion.Status == CommunityGoogleCallbackCompletionStatus.Verified;
        if (mustHaveIdentity != (completion.VerifiedIdentity is not null))
        {
            throw new ArgumentException(
                "Only verified completion may contain identity.",
                nameof(completion));
        }

        if (completion.VerifiedIdentity is not null)
        {
            AccountSessionContractValidator.Validate(completion.VerifiedIdentity);
            if (!string.Equals(
                    completion.VerifiedIdentity.Issuer.AbsoluteUri,
                    CommunityGoogleAuthorizationCallbackPolicy
                        .CanonicalGoogleIssuer.AbsoluteUri,
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Verified completion must use the canonical issuer.",
                    nameof(completion));
            }
        }
    }

    internal static void Validate(
        CommunityGoogleCallbackBrowserResponseDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (!Enum.IsDefined(descriptor.Outcome) ||
            !string.Equals(descriptor.ContentType, ContentType, StringComparison.Ordinal) ||
            !string.Equals(descriptor.CacheControl, CacheControl, StringComparison.Ordinal) ||
            !string.Equals(descriptor.ReferrerPolicy, ReferrerPolicy, StringComparison.Ordinal) ||
            !string.Equals(
                descriptor.ContentTypeOptions,
                ContentTypeOptions,
                StringComparison.Ordinal) ||
            string.IsNullOrEmpty(descriptor.Body) ||
            descriptor.Body.Length > MaximumBodyLength ||
            descriptor.Body.Any(character => character is < '\x20' or > '\x7e'))
        {
            throw new ArgumentException(
                "Callback browser response is not the exact reviewed policy.",
                nameof(descriptor));
        }

        var expected = descriptor.Outcome switch
        {
            CommunityGoogleCallbackBrowserOutcome.Completed =>
                (StatusCode: 200, Body: "Sign-in complete. Return to KeyDeck Studio."),
            CommunityGoogleCallbackBrowserOutcome.Cancelled =>
                (StatusCode: 200, Body: "Sign-in was cancelled. Return to KeyDeck Studio."),
            CommunityGoogleCallbackBrowserOutcome.Failed =>
                (StatusCode: 400, Body: "Sign-in could not be completed. Return to KeyDeck Studio."),
            _ => throw new ArgumentOutOfRangeException(nameof(descriptor)),
        };
        if (descriptor.StatusCode != expected.StatusCode ||
            !string.Equals(descriptor.Body, expected.Body, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Callback browser outcome metadata is inconsistent.",
                nameof(descriptor));
        }

        CommunityGoogleCallbackCookiePolicy.Validate(descriptor.CookieDeletion);
        if (!descriptor.CookieDeletion.IsDeletion)
        {
            throw new ArgumentException(
                "Callback browser response must delete its correlation cookie.",
                nameof(descriptor));
        }
    }

    private static CommunityGoogleCallbackBrowserResponseDescriptor Exact(
        CommunityGoogleCallbackBrowserOutcome outcome,
        int statusCode,
        string body) =>
        new(
            outcome,
            statusCode,
            ContentType,
            CacheControl,
            ReferrerPolicy,
            ContentTypeOptions,
            body,
            CommunityGoogleCallbackCookiePolicy.CreateDeletion());
}
