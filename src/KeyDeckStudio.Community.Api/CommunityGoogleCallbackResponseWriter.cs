using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Framework-neutral response sink. Implementations must copy borrowed body bytes
/// before the returned operation completes.
/// </summary>
internal interface ICommunityGoogleCallbackResponseSink
{
    void SetStatusCode(int statusCode);

    void SetHeader(string name, string value);

    void DeleteCookie(CommunityGoogleCallbackCookieDescriptor deletion);

    ValueTask WriteBodyAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken);
}

/// <summary>
/// Revalidates and writes one callback response in an exact mutation order.
/// </summary>
internal static class CommunityGoogleCallbackResponseWriter
{
    internal const string ContentTypeHeader = "Content-Type";
    internal const string CacheControlHeader = "Cache-Control";
    internal const string ReferrerPolicyHeader = "Referrer-Policy";
    internal const string ContentTypeOptionsHeader = "X-Content-Type-Options";

    internal static async ValueTask WriteAsync(
        CommunityGoogleCallbackBrowserResponseDescriptor descriptor,
        ICommunityGoogleCallbackResponseSink sink,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(sink);
        CommunityGoogleCallbackBrowserResponsePolicy.Validate(descriptor);
        cancellationToken.ThrowIfCancellationRequested();

        var body = Encoding.ASCII.GetBytes(descriptor.Body);
        try
        {
            if (body.Length is < 1 or >
                CommunityGoogleCallbackBrowserResponsePolicy.MaximumBodyLength)
            {
                throw new ArgumentException(
                    "Callback response body is outside the reviewed bound.",
                    nameof(descriptor));
            }

            sink.SetStatusCode(descriptor.StatusCode);
            sink.SetHeader(ContentTypeHeader, descriptor.ContentType);
            sink.SetHeader(CacheControlHeader, descriptor.CacheControl);
            sink.SetHeader(ReferrerPolicyHeader, descriptor.ReferrerPolicy);
            sink.SetHeader(
                ContentTypeOptionsHeader,
                descriptor.ContentTypeOptions);
            sink.DeleteCookie(descriptor.CookieDeletion);
            await sink.WriteBodyAsync(body, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(body);
        }
    }
}
