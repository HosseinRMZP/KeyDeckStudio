using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed record CommunityAuthenticatedSignInBuildResult(
    bool IsValid,
    CommunityAuthenticatedTokenServiceBuildFailure Failure,
    CommunityAuthenticatedSignInComposition? Composition)
{
    public override string ToString() =>
        $"{nameof(CommunityAuthenticatedSignInBuildResult)} {{ " +
        $"IsValid = {IsValid}, Failure = {Failure}, " +
        $"Composition = {(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Resolves protected keys into one owned, unregistered sign-in composition.
/// </summary>
internal static class CommunityAuthenticatedSignInBuilder
{
    internal static async ValueTask<CommunityAuthenticatedSignInBuildResult>
        CreateAsync(
            CommunityIdentityRepositoryComposition repository,
            IProtectedConfigurationReferenceResolver resolver,
            ProtectedConfigurationReference signingKeyReference,
            ProtectedConfigurationReference refreshHashKeyReference,
            TimeSpan resolutionTimeout,
            CommunityAccessTokenIssuanceOptions accessTokenOptions,
            ICommunityAccessTokenTimeSource timeSource,
            ICommunityAccessTokenIdSource tokenIdSource,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ObjectDisposedException.ThrowIf(repository.IsDisposed, repository);

        var emailAccountReader =
            new RepositoryEmailAccountReader(repository.Repository);
        var built =
            await CommunityAuthenticatedTokenServiceBuilder.CreateAsync(
                repository,
                resolver,
                signingKeyReference,
                refreshHashKeyReference,
                resolutionTimeout,
                accessTokenOptions,
                timeSource,
                tokenIdSource,
                cancellationToken).ConfigureAwait(false);
        if (!built.IsValid || built.Composition is null)
        {
            return new(false, built.Failure, null);
        }

        CommunityAuthenticatedSignInComposition composition;
        try
        {
            composition = new(emailAccountReader, built.Composition);
        }
        catch
        {
            await built.Composition.DisposeAsync().ConfigureAwait(false);
            return new(
                false,
                CommunityAuthenticatedTokenServiceBuildFailure
                    .CompositionUnavailable,
                null);
        }

        return new(
            true,
            CommunityAuthenticatedTokenServiceBuildFailure.None,
            composition);
    }

    private sealed class RepositoryEmailAccountReader(
        IIdentityRepositoryReader repository) : IEmailSignInAccountReader
    {
        public ValueTask<UserAccount?> FindByIdAsync(
            Guid userAccountId,
            CancellationToken cancellationToken) =>
            repository.GetAccountAsync(userAccountId, cancellationToken);
    }
}
