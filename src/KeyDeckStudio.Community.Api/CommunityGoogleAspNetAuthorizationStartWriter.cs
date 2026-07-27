using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace KeyDeckStudio.Community.Api;

/// <summary>Unregistered exact ASP.NET response writer for one prepared authorization.</summary>
internal static class CommunityGoogleAspNetAuthorizationStartWriter
{
    internal static void WriteAndDispose(
        CommunityGoogleAuthorizationPreparationResult preparation,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(response);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (response.HasStarted)
            {
                throw new InvalidOperationException(
                    "ASP.NET authorization response has already started.");
            }

            ValidateAuthorizationUri(preparation.AuthorizationUri);
            CommunityGoogleCallbackCookiePolicy.Validate(
                preparation.CookieDescriptor);
            if (preparation.CookieDescriptor.IsDeletion)
            {
                throw new ArgumentException(
                    "Authorization start requires an exact cookie write.",
                    nameof(preparation));
            }

            Span<byte> temporary = stackalloc byte[43];
            try
            {
                preparation.CallbackCorrelationReference.CopyTo(temporary);
                var value = Encoding.ASCII.GetString(temporary);
                if (!CommunityGoogleAspNetCallbackRequestReader
                        .IsCanonicalCorrelation(value))
                {
                    throw new ArgumentException(
                        "Authorization correlation is invalid.",
                        nameof(preparation));
                }

                response.Headers.CacheControl = "no-store";
                response.Headers["Referrer-Policy"] = "no-referrer";
                response.Headers["X-Content-Type-Options"] = "nosniff";
                response.Cookies.Append(
                    preparation.CookieDescriptor.Name,
                    value,
                    new CookieOptions
                    {
                        Path = preparation.CookieDescriptor.Path,
                        Secure = preparation.CookieDescriptor.Secure,
                        HttpOnly = preparation.CookieDescriptor.HttpOnly,
                        SameSite = SameSiteMode.Lax,
                        Expires = preparation.CookieDescriptor.ExpiresAt,
                        MaxAge = preparation.CookieDescriptor.MaxAge,
                        IsEssential = true,
                    });
                response.StatusCode = StatusCodes.Status302Found;
                response.Headers.Location =
                    preparation.AuthorizationUri.AbsoluteUri;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(temporary);
            }
        }
        finally
        {
            preparation.Dispose();
        }
    }

    private static void ValidateAuthorizationUri(Uri authorizationUri)
    {
        ArgumentNullException.ThrowIfNull(authorizationUri);
        var endpoint = CommunityGoogleAuthorizationRequestBuilder.AuthorizationEndpoint;
        if (!authorizationUri.IsAbsoluteUri ||
            !string.Equals(authorizationUri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) ||
            !string.Equals(authorizationUri.Host, endpoint.Host, StringComparison.Ordinal) ||
            authorizationUri.Port != endpoint.Port ||
            !string.Equals(authorizationUri.AbsolutePath, endpoint.AbsolutePath, StringComparison.Ordinal) ||
            authorizationUri.UserInfo.Length != 0 ||
            authorizationUri.Fragment.Length != 0)
        {
            throw new ArgumentException(
                "Authorization redirect is not the exact reviewed endpoint.",
                nameof(authorizationUri));
        }

        var query = QueryHelpers.ParseQuery(authorizationUri.Query);
        if (!query.TryGetValue("redirect_uri", out var callbackValues) ||
            callbackValues.Count != 1 ||
            !Uri.TryCreate(callbackValues[0], UriKind.Absolute, out var callback) ||
            !string.Equals(callback.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) ||
            callback.UserInfo.Length != 0 ||
            callback.Fragment.Length != 0 ||
            callback.Query.Length != 0 ||
            !string.Equals(
                callback.AbsolutePath,
                CommunityGoogleAuthorizationRequestBuilder.CallbackPath,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Authorization redirect URI is not an exact HTTPS callback.",
                nameof(authorizationUri));
        }
    }
}
