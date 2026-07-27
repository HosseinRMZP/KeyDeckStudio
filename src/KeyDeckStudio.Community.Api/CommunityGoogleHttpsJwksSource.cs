using System.Net;
using System.Net.Http.Headers;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Unregistered fixed-endpoint HTTPS JWKS source with bounded response handling.
/// </summary>
internal sealed class CommunityGoogleHttpsJwksSource : ICommunityGoogleJwksSource, IDisposable
{
    internal const int MaximumResponseBytes = 65_536;
    internal static readonly Uri CanonicalJwksEndpoint =
        new("https://www.googleapis.com/oauth2/v3/certs");
    internal static readonly TimeSpan MinimumTimeout = TimeSpan.FromMilliseconds(100);
    internal static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient client;
    private readonly TimeSpan timeout;
    private bool disposed;

    internal CommunityGoogleHttpsJwksSource(
        HttpMessageHandler handler,
        TimeSpan timeout,
        bool disposeHandler = false)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ValidateTimeout(timeout);
        client = new HttpClient(handler, disposeHandler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        this.timeout = timeout;
    }

    internal static CommunityGoogleHttpsJwksSource CreateDefault(TimeSpan timeout)
    {
        ValidateTimeout(timeout);
        return new CommunityGoogleHttpsJwksSource(
            CreateHardenedHandler(timeout),
            timeout,
            disposeHandler: true);
    }

    internal static SocketsHttpHandler CreateHardenedHandler(TimeSpan connectTimeout)
    {
        ValidateTimeout(connectTimeout);
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = connectTimeout,
            Credentials = null,
            MaxResponseHeadersLength = 16,
            PreAuthenticate = false,
            UseCookies = false,
        };
    }

    public async ValueTask<CommunityGoogleJwksSourceResult> FetchAsync(
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        using var timeoutCancellation = new CancellationTokenSource(timeout);
        using var operationCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCancellation.Token);
        using var request = new HttpRequestMessage(HttpMethod.Get, CanonicalJwksEndpoint)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                operationCancellation.Token).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK ||
                response.RequestMessage?.RequestUri is null ||
                !Uri.Equals(response.RequestMessage.RequestUri, CanonicalJwksEndpoint) ||
                !TryGetFreshness(response.Headers, out var freshFor) ||
                !HasAcceptedContentHeaders(response.Content.Headers))
            {
                return Unavailable();
            }

            var document = await ReadBoundedAsync(
                response.Content,
                operationCancellation.Token).ConfigureAwait(false);
            return document is null
                ? Unavailable()
                : new CommunityGoogleJwksSourceResult(
                    CommunityGoogleJwksSourceStatus.Succeeded,
                    document,
                    freshFor);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or
                IOException or
                OperationCanceledException or
                InvalidOperationException or
                NotSupportedException or
                ObjectDisposedException)
        {
            return Unavailable();
        }
    }

    public void Dispose()
    {
        if (!disposed)
        {
            disposed = true;
            client.Dispose();
        }
    }

    private static bool TryGetFreshness(
        HttpResponseHeaders headers,
        out TimeSpan freshFor)
    {
        freshFor = TimeSpan.Zero;
        var cacheControl = headers.CacheControl;
        if (cacheControl is null ||
            cacheControl.NoCache ||
            cacheControl.NoStore ||
            cacheControl.Private ||
            cacheControl.MaxAge is null)
        {
            return false;
        }

        var age = headers.Age.GetValueOrDefault();
        if (age < TimeSpan.Zero)
        {
            return false;
        }

        var remaining = cacheControl.MaxAge.Value - age;
        if (remaining < CommunityGoogleJwksSnapshotCache.MinimumFreshness)
        {
            return false;
        }

        freshFor = remaining > CommunityGoogleJwksSnapshotCache.MaximumFreshness
            ? CommunityGoogleJwksSnapshotCache.MaximumFreshness
            : remaining;
        return true;
    }

    private static bool HasAcceptedContentHeaders(HttpContentHeaders headers)
    {
        var mediaType = headers.ContentType?.MediaType;
        var charset = headers.ContentType?.CharSet;
        return string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrEmpty(charset) ||
                string.Equals(charset.Trim('"'), "utf-8", StringComparison.OrdinalIgnoreCase)) &&
            headers.ContentType!.Parameters.All(parameter =>
                string.Equals(parameter.Name, "charset", StringComparison.OrdinalIgnoreCase)) &&
            headers.ContentEncoding.Count == 0 &&
            (headers.ContentLength is null ||
                headers.ContentLength is > 0 and <= MaximumResponseBytes);
    }

    private static async Task<byte[]?> ReadBoundedAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var buffer = new MemoryStream(
            content.Headers.ContentLength is > 0 and <= MaximumResponseBytes
                ? checked((int)content.Headers.ContentLength.Value)
                : 0);
        var chunk = new byte[8192];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > MaximumResponseBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.Length == 0 ? null : buffer.ToArray();
    }

    private static void ValidateTimeout(TimeSpan value)
    {
        if (value < MinimumTimeout || value > MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    private static CommunityGoogleJwksSourceResult Unavailable() =>
        new(CommunityGoogleJwksSourceStatus.Unavailable, [], TimeSpan.Zero);
}
