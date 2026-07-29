using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Applies exact framework-neutral outer bounds before authorization preparation.
/// </summary>
internal sealed class CommunityGoogleAuthorizationPreparationRequestAdapter
{
    private readonly ICommunityGoogleAuthorizationAttemptPreparationFlow flow;

    internal CommunityGoogleAuthorizationPreparationRequestAdapter(
        ICommunityGoogleAuthorizationAttemptPreparationFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        this.flow = flow;
    }

    internal async ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        PrepareAsync(
            CommunityGoogleAuthorizationPreparationRequest request,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsValid(request))
        {
            return null;
        }

        try
        {
            return await flow.PrepareAsync(
                request,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsValid(
        CommunityGoogleAuthorizationPreparationRequest request)
    {
        if (request.PublicOrigin is null ||
            request.ClientId is null ||
            request.DesktopRedirectUri is null ||
            request.DesktopPkceChallenge is null)
        {
            return false;
        }

        try
        {
            IdentityStartupGate.Validate(
                IdentityCapabilityConfiguration.Disabled with
                {
                    PublicHttpsOrigin = request.PublicOrigin,
                });
            if (!CommunityGoogleProviderRegistrationPayloadValidator
                .IsValidClientId(request.ClientId))
            {
                return false;
            }

            AuthorizationContractValidator.ValidateLoopbackRedirectUri(
                request.DesktopRedirectUri);
            AuthorizationContractValidator.Validate(
                request.DesktopPkceChallenge);
            return request.DesktopPkceChallenge.Method ==
                PkceChallengeMethod.S256;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
