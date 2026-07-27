using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;

namespace KeyDeckStudio.Community.Api;

/// <summary>Owned request created from one ASP.NET callback; disposal clears its cookie copy.</summary>
internal sealed class CommunityGoogleAspNetCallbackRequestLease : IDisposable
{
    private CommunityGoogleCallbackRequest? request;

    internal CommunityGoogleAspNetCallbackRequestLease(
        CommunityGoogleCallbackRequest request)
    {
        this.request = request;
    }

    internal CommunityGoogleCallbackRequest Request =>
        Volatile.Read(ref request) ??
        throw new ObjectDisposedException(
            nameof(CommunityGoogleAspNetCallbackRequestLease));

    public void Dispose()
    {
        Interlocked.Exchange(ref request, null)?
            .CallbackCorrelationReference.Dispose();
    }
}

/// <summary>Strict unregistered ASP.NET request reader with no body or form access.</summary>
internal static class CommunityGoogleAspNetCallbackRequestReader
{
    private const int CorrelationLength = 43;

    internal static bool TryRead(
        HttpRequest request,
        DateTimeOffset observedAt,
        out CommunityGoogleAspNetCallbackRequestLease? lease)
    {
        ArgumentNullException.ThrowIfNull(request);
        lease = null;
        if (!string.Equals(request.Method, HttpMethods.Get, StringComparison.Ordinal) ||
            !request.IsHttps ||
            request.PathBase.HasValue ||
            request.Path != CommunityGoogleAuthorizationRequestBuilder.CallbackPath ||
            observedAt.Offset != TimeSpan.Zero ||
            request.Query.Count != 2 ||
            !HasExactlyOneCorrelationCookie(request) ||
            !request.Cookies.TryGetValue(
                CommunityGoogleCallbackCookiePolicy.Name,
                out var correlation) ||
            !IsCanonicalCorrelation(correlation))
        {
            return false;
        }

        var decodedCharacters = 0L;
        var parameters = new List<KeyValuePair<string, string?>>(2);
        foreach (var pair in request.Query)
        {
            if (pair.Key.Length is < 1 or > 16 ||
                pair.Value.Count != 1 ||
                pair.Value[0] is not { Length: >= 1 and <= 2048 } value)
            {
                return false;
            }

            decodedCharacters += pair.Key.Length + value.Length;
            if (decodedCharacters >
                CommunityGoogleAuthorizationCallbackQueryParser.MaximumDecodedCharacters)
            {
                return false;
            }

            parameters.Add(new(pair.Key, value));
        }

        Span<byte> cookieBytes = stackalloc byte[CorrelationLength];
        try
        {
            for (var index = 0; index < correlation.Length; index++)
            {
                cookieBytes[index] = (byte)correlation[index];
            }

            var secret = ProtectedConfigurationSecret.Create(cookieBytes);
            lease = new CommunityGoogleAspNetCallbackRequestLease(
                new CommunityGoogleCallbackRequest(
                    secret,
                    parameters.AsReadOnly(),
                    observedAt));
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(cookieBytes);
        }
    }

    private static bool HasExactlyOneCorrelationCookie(HttpRequest request)
    {
        var count = 0;
        var prefix = CommunityGoogleCallbackCookiePolicy.Name + "=";
        foreach (var header in request.Headers.Cookie)
        {
            if (header is null)
            {
                return false;
            }

            foreach (var segment in header.Split(';'))
            {
                if (segment.TrimStart().StartsWith(prefix, StringComparison.Ordinal))
                {
                    count++;
                    if (count > 1)
                    {
                        return false;
                    }
                }
            }
        }

        return count == 1;
    }

    internal static bool IsCanonicalCorrelation(string value)
    {
        if (value.Length != CorrelationLength ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_'))
        {
            return false;
        }

        Span<byte> encoded = stackalloc byte[44];
        Span<byte> decoded = stackalloc byte[32];
        Span<byte> canonical = stackalloc byte[44];
        try
        {
            for (var index = 0; index < value.Length; index++)
            {
                encoded[index] = value[index] switch
                {
                    '-' => (byte)'+',
                    '_' => (byte)'/',
                    var character => (byte)character,
                };
            }

            encoded[^1] = (byte)'=';
            if (Base64.DecodeFromUtf8(
                    encoded,
                    decoded,
                    out var consumed,
                    out var written) != OperationStatus.Done ||
                consumed != encoded.Length ||
                written != decoded.Length ||
                Base64.EncodeToUtf8(
                    decoded,
                    canonical,
                    out var canonicalConsumed,
                    out var canonicalWritten) != OperationStatus.Done ||
                canonicalConsumed != decoded.Length ||
                canonicalWritten != canonical.Length)
            {
                return false;
            }

            for (var index = 0; index < value.Length; index++)
            {
                canonical[index] = canonical[index] switch
                {
                    (byte)'+' => (byte)'-',
                    (byte)'/' => (byte)'_',
                    var character => character,
                };
                if (canonical[index] != (byte)value[index])
                {
                    return false;
                }
            }

            return canonical[^1] == (byte)'=';
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
            CryptographicOperations.ZeroMemory(decoded);
            CryptographicOperations.ZeroMemory(canonical);
        }
    }
}

/// <summary>Unregistered ASP.NET response sink used only through the reviewed writer.</summary>
internal sealed class CommunityGoogleAspNetCallbackResponseSink :
    ICommunityGoogleCallbackResponseSink
{
    private readonly HttpResponse response;

    internal CommunityGoogleAspNetCallbackResponseSink(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        this.response = response;
    }

    public void SetStatusCode(int statusCode)
    {
        ThrowIfStarted();
        response.StatusCode = statusCode;
    }

    public void SetHeader(string name, string value)
    {
        ThrowIfStarted();
        response.Headers[name] = value;
    }

    public void DeleteCookie(CommunityGoogleCallbackCookieDescriptor deletion)
    {
        ThrowIfStarted();
        CommunityGoogleCallbackCookiePolicy.Validate(deletion);
        if (!deletion.IsDeletion)
        {
            throw new ArgumentException(
                "ASP.NET callback sink accepts only exact cookie deletion.",
                nameof(deletion));
        }

        response.Cookies.Delete(
            deletion.Name,
            new CookieOptions
            {
                Path = deletion.Path,
                Secure = deletion.Secure,
                HttpOnly = deletion.HttpOnly,
                SameSite = SameSiteMode.Lax,
                Expires = deletion.ExpiresAt,
                MaxAge = deletion.MaxAge,
                IsEssential = true,
            });
    }

    public ValueTask WriteBodyAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken) =>
        response.Body.WriteAsync(body, cancellationToken);

    private void ThrowIfStarted()
    {
        if (response.HasStarted)
        {
            throw new InvalidOperationException(
                "ASP.NET callback response has already started.");
        }
    }
}
