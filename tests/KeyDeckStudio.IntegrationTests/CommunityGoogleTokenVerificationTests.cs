using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleTokenVerificationTests
{
    private const string ClientId =
        "1234567890-token-verification.apps.googleusercontent.com";
    private const string CompactIdToken =
        "eyJhbGciOiJSUzI1NiIsImtpZCI6ImtleS0xIn0." +
        "eyJpc3MiOiJodHRwczovL2FjY291bnRzLmdvb2dsZS5jb20ifQ." +
        "c2lnbmF0dXJl";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SuccessfulResponseFlowsOnlyIdTokenToJwksVerifier()
    {
        var response = SuccessResponse(extra: true);
        var transport = new RecordingTransport(response);
        var verifier = new RecordingVerifier(Verified());
        using var request = ExchangeRequest();

        var result = await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
            ClientId,
            transport,
            verifier).ExchangeAndVerifyAsync(request.Value, CancellationToken.None);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Verified, result.Status);
        Assert.Equal("google-subject-123", result.VerifiedIdentity!.Subject);
        Assert.Equal(1, transport.CallCount);
        Assert.Equal(1, verifier.CallCount);
        Assert.Equal(ClientId, verifier.Request!.ExpectedClientId);
        Assert.Equal(request.Value.ConsumedAttempt.NonceHash, verifier.Request.ExpectedNonceHash);
        Assert.Equal(Now.AddMinutes(1), verifier.Request.ObservedAt);
        Assert.Equal(CompactIdToken, verifier.IdToken);
        Assert.True(response.ResponseBody!.IsDisposed);
        Assert.True(verifier.Request.IdToken.IsDisposed);
    }

    [Theory]
    [InlineData(
        CommunityGoogleTokenEndpointStatus.Rejected,
        CommunityGoogleCodeExchangeStatus.Rejected)]
    [InlineData(
        CommunityGoogleTokenEndpointStatus.Unavailable,
        CommunityGoogleCodeExchangeStatus.Unavailable)]
    public async Task ClosedTransportFailureNeverReachesVerifier(
        CommunityGoogleTokenEndpointStatus endpointStatus,
        CommunityGoogleCodeExchangeStatus expected)
    {
        var verifier = new RecordingVerifier(Verified());
        using var request = ExchangeRequest();

        var result = await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
            ClientId,
            new RecordingTransport(new CommunityGoogleTokenEndpointResult(endpointStatus, null)),
            verifier).ExchangeAndVerifyAsync(request.Value, CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.VerifiedIdentity);
        Assert.Equal(0, verifier.CallCount);
    }

    [Theory]
    [MemberData(nameof(InvalidSuccessBodies))]
    public async Task MalformedSuccessResponseFailsClosed(string body)
    {
        using var responseBody = Secret(body);
        var response = new CommunityGoogleTokenEndpointResult(
            CommunityGoogleTokenEndpointStatus.Succeeded,
            responseBody);
        var verifier = new RecordingVerifier(Verified());
        using var request = ExchangeRequest();

        var result = await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
            ClientId,
            new RecordingTransport(response),
            verifier).ExchangeAndVerifyAsync(request.Value, CancellationToken.None);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Rejected, result.Status);
        Assert.Null(result.VerifiedIdentity);
        Assert.Equal(0, verifier.CallCount);
        Assert.True(responseBody.IsDisposed);
    }

    public static TheoryData<string> InvalidSuccessBodies() =>
        new()
        {
            "{}",
            """{"access_token":"access","expires_in":3600,"token_type":"Bearer"}""",
            $$"""{"access_token":"access","expires_in":0,"token_type":"Bearer","id_token":"{{CompactIdToken}}"}""",
            $$"""{"access_token":"access","expires_in":3600,"token_type":"bearer","id_token":"{{CompactIdToken}}"}""",
            $$"""{"access_token":"access","expires_in":3600,"token_type":"Bearer","id_token":"a.b"}""",
            $$"""{"access_token":"access","expires_in":3600,"token_type":"Bearer","id_token":"{{CompactIdToken}}","id_token":"{{CompactIdToken}}"}""",
            """{"access_token":"access","expires_in":3600,"token_type":"Bearer","id_token":"a\u002Eb.c"}""",
            """{"access_token":"access","expires_in":3600,"token_type":"Bearer","id_token":17}""",
            """[]""",
            """{"access_token":"access","expires_in":3600,"token_type":"Bearer","id_token":"a.b.c"} trailing""",
        };

    [Theory]
    [InlineData(
        CommunityGoogleIdTokenVerificationStatus.Rejected,
        CommunityGoogleCodeExchangeStatus.Rejected)]
    [InlineData(
        CommunityGoogleIdTokenVerificationStatus.Unavailable,
        CommunityGoogleCodeExchangeStatus.Unavailable)]
    public async Task ClosedVerifierFailureMapsWithoutIdentity(
        CommunityGoogleIdTokenVerificationStatus verificationStatus,
        CommunityGoogleCodeExchangeStatus expected)
    {
        using var request = ExchangeRequest();
        var result = await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
            ClientId,
            new RecordingTransport(SuccessResponse()),
            new RecordingVerifier(
                new CommunityGoogleIdTokenVerificationResult(
                    verificationStatus,
                    null))).ExchangeAndVerifyAsync(request.Value, CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.VerifiedIdentity);
    }

    [Fact]
    public async Task InvalidVerifierResultFailsClosed()
    {
        using var request = ExchangeRequest();
        var result = await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
            ClientId,
            new RecordingTransport(SuccessResponse()),
            new RecordingVerifier(
                new CommunityGoogleIdTokenVerificationResult(
                    CommunityGoogleIdTokenVerificationStatus.Verified,
                    null))).ExchangeAndVerifyAsync(request.Value, CancellationToken.None);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Rejected, result.Status);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task PortFailuresAreGenericAndDisposeSecrets(
        bool transportThrows,
        bool verifierThrows)
    {
        var response = SuccessResponse();
        var verifier = new RecordingVerifier(Verified(), throwFailure: verifierThrows);
        using var request = ExchangeRequest();

        var result = await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
            ClientId,
            new RecordingTransport(response, throwFailure: transportThrows),
            verifier).ExchangeAndVerifyAsync(request.Value, CancellationToken.None);

        Assert.Equal(CommunityGoogleCodeExchangeStatus.Unavailable, result.Status);
        if (transportThrows)
        {
            Assert.False(response.ResponseBody!.IsDisposed);
            response.Dispose();
        }
        else
        {
            Assert.True(response.ResponseBody!.IsDisposed);
            Assert.True(verifier.Request!.IdToken.IsDisposed);
        }
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var request = ExchangeRequest();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await new CommunityGoogleAuthorizationCodeExchangeCoordinator(
                ClientId,
                new RecordingTransport(SuccessResponse()),
                new RecordingVerifier(Verified())).ExchangeAndVerifyAsync(
                    request.Value,
                    cancellation.Token));
    }

    [Fact]
    public void ContractsRedactTokensAndEnforceBodyOwnership()
    {
        using var body = Secret(SuccessJson());
        using var response = new CommunityGoogleTokenEndpointResult(
            CommunityGoogleTokenEndpointStatus.Succeeded,
            body);
        CommunityGoogleTokenVerificationPolicy.Validate(response);

        Assert.DoesNotContain("access-value", response.ToString(), StringComparison.Ordinal);
        using var unexpectedBody = Secret("unexpected");
        Assert.Throws<ArgumentException>(
            () => CommunityGoogleTokenVerificationPolicy.Validate(
                new CommunityGoogleTokenEndpointResult(
                    CommunityGoogleTokenEndpointStatus.Rejected,
                    unexpectedBody)));
    }

    private static CommunityGoogleTokenEndpointResult SuccessResponse(bool extra = false) =>
        new(
            CommunityGoogleTokenEndpointStatus.Succeeded,
            Secret(SuccessJson(extra)));

    private static string SuccessJson(bool extra = false) =>
        $$"""
        {
          "access_token":"access-value",
          "expires_in":3600,
          "token_type":"Bearer",
          "id_token":"{{CompactIdToken}}"{{(extra ? ""","scope":"openid email","future":{"ignored":true}""" : string.Empty)}}
        }
        """;

    private static CommunityGoogleIdTokenVerificationResult Verified() =>
        new(
            CommunityGoogleIdTokenVerificationStatus.Verified,
            new ExternalIdentityKey(
                IdentityContractValidator.CurrentVersion,
                CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
                "google-subject-123"));

    private static ExchangeRequestLease ExchangeRequest()
    {
        var id = Guid.NewGuid();
        var expiresAt = Now.AddMinutes(5);
        var state = new ProviderAuthorizationAttemptState(
            IdentityContractValidator.CurrentVersion,
            id,
            ExternalAuthorizationProvider.Google,
            new Uri("http://127.0.0.1:49152/callback/random-path"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A"),
            Encode(0x31),
            Encode(0x32),
            new TransientSecretLease(
                IdentityContractValidator.CurrentVersion,
                Guid.NewGuid(),
                id,
                TransientSecretPurpose.ProviderPkceVerifier,
                Now,
                expiresAt),
            Now,
            expiresAt,
            Now.AddMinutes(1),
            2);
        return new ExchangeRequestLease(
            new CommunityGoogleAuthorizationCodeExchangeRequest(
                IdentityContractValidator.CurrentVersion,
                state,
                Secret("4/provider-authorization-code"),
                Secret("abcdefghijklmnopqrstuvwxyzABCDE_0123456789A")));
    }

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes(value));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class ExchangeRequestLease(
        CommunityGoogleAuthorizationCodeExchangeRequest value) : IDisposable
    {
        internal CommunityGoogleAuthorizationCodeExchangeRequest Value { get; } = value;

        public void Dispose()
        {
            Value.AuthorizationCode.Dispose();
            Value.ProviderPkceVerifier.Dispose();
        }
    }

    private sealed class RecordingTransport(
        CommunityGoogleTokenEndpointResult result,
        bool throwFailure = false) : ICommunityGoogleTokenEndpointTransport
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        public ValueTask<CommunityGoogleTokenEndpointResult> ExchangeAsync(
            CommunityGoogleAuthorizationCodeExchangeRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref callCount);
            if (throwFailure)
            {
                throw new InvalidOperationException("Synthetic transport failure.");
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class RecordingVerifier(
        CommunityGoogleIdTokenVerificationResult result,
        bool throwFailure = false) : ICommunityGoogleJwksIdTokenVerifier
    {
        private int callCount;

        internal int CallCount => Volatile.Read(ref callCount);

        internal CommunityGoogleIdTokenVerificationRequest? Request { get; private set; }

        internal string? IdToken { get; private set; }

        public ValueTask<CommunityGoogleIdTokenVerificationResult> VerifyAsync(
            CommunityGoogleIdTokenVerificationRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref callCount);
            Request = request;
            var bytes = new byte[request.IdToken.Length];
            request.IdToken.CopyTo(bytes);
            try
            {
                IdToken = Encoding.ASCII.GetString(bytes);
            }
            finally
            {
                Array.Clear(bytes);
            }

            if (throwFailure)
            {
                throw new InvalidOperationException("Synthetic JWKS failure.");
            }

            return ValueTask.FromResult(result);
        }
    }
}
