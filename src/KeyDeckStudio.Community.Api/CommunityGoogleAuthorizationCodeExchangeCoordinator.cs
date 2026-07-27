using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Unregistered token-free exchange coordinator over future transport and JWKS seams.
/// </summary>
internal sealed class CommunityGoogleAuthorizationCodeExchangeCoordinator
    : ICommunityGoogleAuthorizationCodeExchange
{
    private readonly string expectedClientId;
    private readonly ICommunityGoogleTokenEndpointTransport transport;
    private readonly ICommunityGoogleJwksIdTokenVerifier verifier;

    internal CommunityGoogleAuthorizationCodeExchangeCoordinator(
        string expectedClientId,
        ICommunityGoogleTokenEndpointTransport transport,
        ICommunityGoogleJwksIdTokenVerifier verifier)
    {
        if (!CommunityGoogleProviderRegistrationPayloadValidator.IsValidClientId(
                expectedClientId))
        {
            throw new ArgumentException("Expected client ID is invalid.", nameof(expectedClientId));
        }

        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(verifier);
        this.expectedClientId = expectedClientId;
        this.transport = transport;
        this.verifier = verifier;
    }

    public async ValueTask<CommunityGoogleAuthorizationCodeExchangeResult>
        ExchangeAndVerifyAsync(
            CommunityGoogleAuthorizationCodeExchangeRequest request,
            CancellationToken cancellationToken)
    {
        try
        {
            CommunityGoogleAuthorizationCallbackPolicy.Validate(request);
        }
        catch (ArgumentException)
        {
            return Rejected();
        }

        cancellationToken.ThrowIfCancellationRequested();
        CommunityGoogleTokenEndpointResult response;
        try
        {
            response = await transport.ExchangeAsync(request, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Unavailable();
        }

        using (response)
        {
            try
            {
                CommunityGoogleTokenVerificationPolicy.Validate(response);
            }
            catch (ArgumentException)
            {
                return Rejected();
            }

            if (response.Status == CommunityGoogleTokenEndpointStatus.Rejected)
            {
                return Rejected();
            }

            if (response.Status == CommunityGoogleTokenEndpointStatus.Unavailable)
            {
                return Unavailable();
            }

            if (!CommunityGoogleTokenVerificationPolicy.TryExtractIdToken(
                    response,
                    out var idToken) ||
                idToken is null)
            {
                return Rejected();
            }

            using (idToken)
            {
                var verificationRequest = new CommunityGoogleIdTokenVerificationRequest(
                    IdentityContractValidator.CurrentVersion,
                    idToken,
                    expectedClientId,
                    request.ConsumedAttempt.NonceHash,
                    request.ConsumedAttempt.ConsumedAt!.Value);
                try
                {
                    CommunityGoogleTokenVerificationPolicy.Validate(verificationRequest);
                    var verified = await verifier.VerifyAsync(
                        verificationRequest,
                        cancellationToken).ConfigureAwait(false);
                    CommunityGoogleTokenVerificationPolicy.Validate(verified);
                    return verified.Status switch
                    {
                        CommunityGoogleIdTokenVerificationStatus.Verified =>
                            new CommunityGoogleAuthorizationCodeExchangeResult(
                                CommunityGoogleCodeExchangeStatus.Verified,
                                verified.VerifiedIdentity),
                        CommunityGoogleIdTokenVerificationStatus.Rejected => Rejected(),
                        _ => Unavailable(),
                    };
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (ArgumentException)
                {
                    return Rejected();
                }
                catch
                {
                    return Unavailable();
                }
            }
        }
    }

    private static CommunityGoogleAuthorizationCodeExchangeResult Rejected() =>
        new(CommunityGoogleCodeExchangeStatus.Rejected, null);

    private static CommunityGoogleAuthorizationCodeExchangeResult Unavailable() =>
        new(CommunityGoogleCodeExchangeStatus.Unavailable, null);
}
