using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal enum CommunityAuthenticatedTokenServiceBuildFailure
{
    None = 0,
    SigningKeyUnavailable = 1,
    InvalidSigningKey = 2,
    RefreshHashKeyUnavailable = 3,
    InvalidRefreshHashKey = 4,
    CompositionUnavailable = 5,
}

internal sealed record CommunityAuthenticatedTokenServiceBuildResult(
    bool IsValid,
    CommunityAuthenticatedTokenServiceBuildFailure Failure,
    CommunityAuthenticatedTokenServiceComposition? Composition)
{
    public override string ToString() =>
        $"{nameof(CommunityAuthenticatedTokenServiceBuildResult)} {{ " +
        $"IsValid = {IsValid}, Failure = {Failure}, " +
        $"Composition = {(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Resolves both key references and returns one owned unregistered token
/// service, or releases the supplied repository and all partial state.
/// </summary>
internal static class CommunityAuthenticatedTokenServiceBuilder
{
    internal static async ValueTask<CommunityAuthenticatedTokenServiceBuildResult>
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
        ValidateInputs(
            repository,
            resolver,
            signingKeyReference,
            refreshHashKeyReference,
            resolutionTimeout,
            accessTokenOptions,
            timeSource,
            tokenIdSource);

        CommunityEs256SigningKeyHandle? signingKey = null;
        CommunityRefreshTokenHashKeyHandle? refreshHashKey = null;
        var ownershipTransferred = false;
        try
        {
            using (var secret =
                await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                    resolver,
                    signingKeyReference,
                    resolutionTimeout,
                    cancellationToken).ConfigureAwait(false))
            {
                if (secret is null)
                {
                    return Failure(
                        CommunityAuthenticatedTokenServiceBuildFailure
                            .SigningKeyUnavailable);
                }

                var built = CommunityEs256SigningKeyHandle.Create(secret);
                if (!built.IsValid || built.Handle is null)
                {
                    return Failure(
                        CommunityAuthenticatedTokenServiceBuildFailure
                            .InvalidSigningKey);
                }

                signingKey = built.Handle;
            }

            using (var secret =
                await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                    resolver,
                    refreshHashKeyReference,
                    resolutionTimeout,
                    cancellationToken).ConfigureAwait(false))
            {
                if (secret is null)
                {
                    return Failure(
                        CommunityAuthenticatedTokenServiceBuildFailure
                            .RefreshHashKeyUnavailable);
                }

                var built = CommunityRefreshTokenHashKeyHandle.Create(secret);
                if (!built.IsValid || built.Handle is null)
                {
                    return Failure(
                        CommunityAuthenticatedTokenServiceBuildFailure
                            .InvalidRefreshHashKey);
                }

                refreshHashKey = built.Handle;
            }

            CommunityAuthenticatedTokenServiceComposition composition;
            try
            {
                composition =
                    CommunityAuthenticatedTokenServiceComposition.Create(
                        repository,
                        signingKey,
                        refreshHashKey,
                        accessTokenOptions,
                        timeSource,
                        tokenIdSource);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Failure(
                    CommunityAuthenticatedTokenServiceBuildFailure
                        .CompositionUnavailable);
            }

            signingKey = null;
            refreshHashKey = null;
            ownershipTransferred = true;
            return new(
                true,
                CommunityAuthenticatedTokenServiceBuildFailure.None,
                composition);
        }
        finally
        {
            if (!ownershipTransferred)
            {
                try
                {
                    signingKey?.Dispose();
                }
                finally
                {
                    try
                    {
                        refreshHashKey?.Dispose();
                    }
                    finally
                    {
                        await repository.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }
        }
    }

    private static void ValidateInputs(
        CommunityIdentityRepositoryComposition repository,
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference signingKeyReference,
        ProtectedConfigurationReference refreshHashKeyReference,
        TimeSpan resolutionTimeout,
        CommunityAccessTokenIssuanceOptions accessTokenOptions,
        ICommunityAccessTokenTimeSource timeSource,
        ICommunityAccessTokenIdSource tokenIdSource)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(signingKeyReference);
        ArgumentNullException.ThrowIfNull(refreshHashKeyReference);
        ArgumentNullException.ThrowIfNull(accessTokenOptions);
        ArgumentNullException.ThrowIfNull(timeSource);
        ArgumentNullException.ThrowIfNull(tokenIdSource);
        ObjectDisposedException.ThrowIf(repository.IsDisposed, repository);
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = signingKeyReference,
            });
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = refreshHashKeyReference,
            });
        if (signingKeyReference == refreshHashKeyReference)
        {
            throw new ArgumentException(
                "Signing and refresh-hash keys require distinct references.",
                nameof(refreshHashKeyReference));
        }

        if (resolutionTimeout <= TimeSpan.Zero ||
            resolutionTimeout >
                BoundedProtectedConfigurationReferenceResolver.MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(resolutionTimeout));
        }
    }

    private static CommunityAuthenticatedTokenServiceBuildResult Failure(
        CommunityAuthenticatedTokenServiceBuildFailure failure) =>
        new(false, failure, null);
}
