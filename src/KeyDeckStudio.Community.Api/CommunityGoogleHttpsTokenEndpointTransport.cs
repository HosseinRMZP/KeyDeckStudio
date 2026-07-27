using System.Buffers;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Unregistered fixed-endpoint Google authorization-code transport.
/// </summary>
internal sealed class CommunityGoogleHttpsTokenEndpointTransport :
    ICommunityGoogleTokenEndpointTransport,
    IDisposable
{
    internal const int MaximumResponseBytes = 4096;
    internal static readonly Uri CanonicalTokenEndpoint =
        new("https://oauth2.googleapis.com/token");
    internal static readonly TimeSpan MinimumTimeout = TimeSpan.FromMilliseconds(100);
    internal static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient client;
    private readonly IProtectedConfigurationReferenceResolver resolver;
    private readonly ProtectedConfigurationReference registrationReference;
    private readonly string expectedClientId;
    private readonly TimeSpan secretResolutionTimeout;
    private readonly TimeSpan requestTimeout;
    private bool disposed;

    internal CommunityGoogleHttpsTokenEndpointTransport(
        HttpMessageHandler handler,
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan requestTimeout,
        bool disposeHandler = false)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(registrationReference);
        if (!CommunityGoogleProviderRegistrationPayloadValidator.IsValidClientId(
                expectedClientId))
        {
            throw new ArgumentException("Expected client ID is invalid.", nameof(expectedClientId));
        }

        ValidateSecretResolutionTimeout(secretResolutionTimeout);
        ValidateRequestTimeout(requestTimeout);
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                ProviderRegistrationReference = registrationReference,
            });

        client = new HttpClient(handler, disposeHandler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        this.resolver = resolver;
        this.registrationReference = registrationReference;
        this.expectedClientId = expectedClientId;
        this.secretResolutionTimeout = secretResolutionTimeout;
        this.requestTimeout = requestTimeout;
    }

    internal static CommunityGoogleHttpsTokenEndpointTransport CreateDefault(
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan requestTimeout)
    {
        ValidateSecretResolutionTimeout(secretResolutionTimeout);
        ValidateRequestTimeout(requestTimeout);
        var handler = CreateHardenedHandler(requestTimeout);
        try
        {
            return new CommunityGoogleHttpsTokenEndpointTransport(
                handler,
                resolver,
                registrationReference,
                expectedClientId,
                secretResolutionTimeout,
                requestTimeout,
                disposeHandler: true);
        }
        catch
        {
            handler.Dispose();
            throw;
        }
    }

    internal static SocketsHttpHandler CreateHardenedHandler(TimeSpan connectTimeout)
    {
        ValidateRequestTimeout(connectTimeout);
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

    public async ValueTask<CommunityGoogleTokenEndpointResult> ExchangeAsync(
        CommunityGoogleAuthorizationCodeExchangeRequest request,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            CommunityGoogleAuthorizationCallbackPolicy.Validate(request);
        }
        catch (ArgumentException)
        {
            return Unavailable();
        }
        catch (ObjectDisposedException)
        {
            return Unavailable();
        }

        using var registrationPayload =
            await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                registrationReference,
                secretResolutionTimeout,
                cancellationToken).ConfigureAwait(false);
        if (registrationPayload is null ||
            !TryReadRegistration(registrationPayload, out var registration) ||
            registration is null)
        {
            return Unavailable();
        }

        using (registration)
        {
            if (!string.Equals(
                    registration.ClientId,
                    expectedClientId,
                    StringComparison.Ordinal))
            {
                return Unavailable();
            }

            SensitiveFormContent? content = null;
            try
            {
                content = SensitiveFormContent.Create(
                    request,
                    registration.ClientId,
                    registration.ClientSecret);
            }
            catch (ArgumentException)
            {
                return Unavailable();
            }
            catch (ObjectDisposedException)
            {
                return Unavailable();
            }

            using (content)
            using (var message = new HttpRequestMessage(HttpMethod.Post, CanonicalTokenEndpoint)
            {
                Content = content,
                Version = HttpVersion.Version20,
                VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
            })
            using (var timeoutCancellation = new CancellationTokenSource(requestTimeout))
            using (var operationCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    timeoutCancellation.Token))
            {
                message.Headers.Accept.Add(
                    new MediaTypeWithQualityHeaderValue("application/json"));
                try
                {
                    using var response = await client.SendAsync(
                        message,
                        HttpCompletionOption.ResponseHeadersRead,
                        operationCancellation.Token).ConfigureAwait(false);
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        return MapFailure(response.StatusCode);
                    }

                    if (response.RequestMessage?.RequestUri is null ||
                        !Uri.Equals(
                            response.RequestMessage.RequestUri,
                            CanonicalTokenEndpoint) ||
                        !HasAcceptedContentHeaders(response.Content.Headers))
                    {
                        return Unavailable();
                    }

                    var body = await ReadBoundedAsync(
                        response.Content,
                        operationCancellation.Token).ConfigureAwait(false);
                    if (body is null)
                    {
                        return Unavailable();
                    }

                    try
                    {
                        return new CommunityGoogleTokenEndpointResult(
                            CommunityGoogleTokenEndpointStatus.Succeeded,
                            ProtectedConfigurationSecret.Create(body));
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(body);
                    }
                }
                catch (OperationCanceledException) when (
                    cancellationToken.IsCancellationRequested)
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

    private static bool TryReadRegistration(
        ProtectedConfigurationSecret payload,
        out RegistrationLease? registration)
    {
        registration = null;
        if (!CommunityGoogleProviderRegistrationPayloadValidator.IsValid(payload))
        {
            return false;
        }

        var temporary = new byte[payload.Length];
        ProtectedConfigurationSecret? clientSecret = null;
        try
        {
            payload.CopyTo(temporary);
            var reader = new Utf8JsonReader(temporary);
            string? clientId = null;
            while (reader.Read())
            {
                if (reader.TokenType is not JsonTokenType.PropertyName)
                {
                    continue;
                }

                if (reader.ValueTextEquals("clientId"u8))
                {
                    reader.Read();
                    clientId = Encoding.ASCII.GetString(reader.ValueSpan);
                }
                else if (reader.ValueTextEquals("clientSecret"u8))
                {
                    reader.Read();
                    clientSecret = ProtectedConfigurationSecret.Create(reader.ValueSpan);
                }
            }

            if (clientId is null || clientSecret is null)
            {
                return false;
            }

            registration = new RegistrationLease(clientId, clientSecret);
            clientSecret = null;
            return true;
        }
        catch (Exception exception) when (
            exception is JsonException or
                ArgumentException or
                ObjectDisposedException)
        {
            return false;
        }
        finally
        {
            clientSecret?.Dispose();
            CryptographicOperations.ZeroMemory(temporary);
        }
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
        var buffer = ArrayPool<byte>.Shared.Rent(MaximumResponseBytes + 1);
        var length = 0;
        try
        {
            while (length < MaximumResponseBytes + 1)
            {
                var read = await stream.ReadAsync(
                    buffer.AsMemory(length, MaximumResponseBytes + 1 - length),
                    cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                length += read;
            }

            return length is < 1 or > MaximumResponseBytes
                ? null
                : buffer.AsSpan(0, length).ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static CommunityGoogleTokenEndpointResult MapFailure(HttpStatusCode status)
    {
        var value = (int)status;
        return value is >= 400 and <= 499 and not 408 and not 429
            ? new CommunityGoogleTokenEndpointResult(
                CommunityGoogleTokenEndpointStatus.Rejected,
                null)
            : Unavailable();
    }

    private static void ValidateSecretResolutionTimeout(TimeSpan value)
    {
        if (value <= TimeSpan.Zero ||
            value > BoundedProtectedConfigurationReferenceResolver.MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    private static void ValidateRequestTimeout(TimeSpan value)
    {
        if (value < MinimumTimeout || value > MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    private static CommunityGoogleTokenEndpointResult Unavailable() =>
        new(CommunityGoogleTokenEndpointStatus.Unavailable, null);

    private sealed class RegistrationLease(
        string clientId,
        ProtectedConfigurationSecret clientSecret) : IDisposable
    {
        internal string ClientId { get; } = clientId;

        internal ProtectedConfigurationSecret ClientSecret { get; } = clientSecret;

        public void Dispose() => ClientSecret.Dispose();
    }

    internal sealed class SensitiveFormContent : HttpContent
    {
        private byte[]? bytes;

        private SensitiveFormContent(byte[] bytes)
        {
            this.bytes = bytes;
            Headers.ContentType =
                new MediaTypeHeaderValue("application/x-www-form-urlencoded");
        }

        internal bool IsCleared => Volatile.Read(ref bytes) is null;

        internal static SensitiveFormContent Create(
            CommunityGoogleAuthorizationCodeExchangeRequest request,
            string clientId,
            ProtectedConfigurationSecret clientSecret)
        {
            var code = Array.Empty<byte>();
            var verifier = Array.Empty<byte>();
            var secret = Array.Empty<byte>();
            try
            {
                code = CopySecret(request.AuthorizationCode);
                verifier = CopySecret(request.ProviderPkceVerifier);
                secret = CopySecret(clientSecret);
                var client = Encoding.ASCII.GetBytes(clientId);
                var redirect = Encoding.ASCII.GetBytes(
                    request.ConsumedAttempt.DesktopRedirectUri.AbsoluteUri);
                var fields = new[]
                {
                    new FormField("code="u8.ToArray(), code),
                    new FormField("&client_id="u8.ToArray(), client),
                    new FormField("&client_secret="u8.ToArray(), secret),
                    new FormField("&code_verifier="u8.ToArray(), verifier),
                    new FormField("&grant_type="u8.ToArray(), "authorization_code"u8.ToArray()),
                    new FormField("&redirect_uri="u8.ToArray(), redirect),
                };
                var length = fields.Sum(field =>
                    field.Prefix.Length + GetEncodedLength(field.Value));
                var form = new byte[length];
                var offset = 0;
                foreach (var field in fields)
                {
                    field.Prefix.CopyTo(form, offset);
                    offset += field.Prefix.Length;
                    offset += WriteEncoded(field.Value, form.AsSpan(offset));
                }

                return new SensitiveFormContent(form);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(code);
                CryptographicOperations.ZeroMemory(verifier);
                CryptographicOperations.ZeroMemory(secret);
            }
        }

        protected override Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context)
        {
            var current = Volatile.Read(ref bytes) ??
                throw new ObjectDisposedException(nameof(SensitiveFormContent));
            return stream.WriteAsync(current).AsTask();
        }

        protected override bool TryComputeLength(out long length)
        {
            length = Volatile.Read(ref bytes)?.Length ?? 0;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            var owned = Interlocked.Exchange(ref bytes, null);
            if (owned is not null)
            {
                CryptographicOperations.ZeroMemory(owned);
            }

            base.Dispose(disposing);
        }

        private static byte[] CopySecret(ProtectedConfigurationSecret secret)
        {
            var copy = new byte[secret.Length];
            secret.CopyTo(copy);
            return copy;
        }

        private static int GetEncodedLength(ReadOnlySpan<byte> value)
        {
            var length = 0;
            foreach (var character in value)
            {
                length += IsUnreserved(character) ? 1 : 3;
            }

            return length;
        }

        private static int WriteEncoded(ReadOnlySpan<byte> value, Span<byte> destination)
        {
            const string hexadecimal = "0123456789ABCDEF";
            var offset = 0;
            foreach (var character in value)
            {
                if (IsUnreserved(character))
                {
                    destination[offset++] = character;
                }
                else
                {
                    destination[offset++] = (byte)'%';
                    destination[offset++] = (byte)hexadecimal[character >> 4];
                    destination[offset++] = (byte)hexadecimal[character & 0x0F];
                }
            }

            return offset;
        }

        private static bool IsUnreserved(byte value) =>
            char.IsAsciiLetterOrDigit((char)value) ||
            value is (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~';

        private sealed record FormField(byte[] Prefix, byte[] Value);
    }
}
