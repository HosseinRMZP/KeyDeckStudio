namespace KeyDeckStudio.Community.Api;

/// <summary>Closed non-sensitive outcome of an unopened repository bootstrap.</summary>
public enum CommunityIdentityRepositoryBootstrapFailure
{
    /// <summary>The owned repository composition was created.</summary>
    None = 0,
    /// <summary>The non-secret persistence intent was invalid.</summary>
    InvalidIntent = 1,
    /// <summary>The configured protected reference did not resolve.</summary>
    ConnectionSecretUnavailable = 2,
    /// <summary>The resolved payload was malformed or contained unreviewed settings.</summary>
    InvalidConnectionPayload = 3,
    /// <summary>The provider rejected the fully overridden connection configuration.</summary>
    ProviderRejected = 4,
}

/// <summary>Owned result of building an unopened repository composition.</summary>
public sealed record CommunityIdentityRepositoryBootstrapResult(
    bool IsValid,
    CommunityIdentityRepositoryBootstrapFailure Failure,
    CommunityIdentityRepositoryComposition? Composition)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityIdentityRepositoryBootstrapResult)} {{ " +
        $"IsValid = {IsValid}, Failure = {Failure}, " +
        $"Composition = {(Composition is null ? "[MISSING]" : "[PRESENT]")} }}";
}

/// <summary>
/// Resolves one connection reference, clears its value and returns only an owned
/// unopened repository composition.
/// </summary>
public static class CommunityIdentityRepositoryBootstrap
{
    /// <summary>Builds one unregistered owned repository without opening a connection.</summary>
    public static async ValueTask<CommunityIdentityRepositoryBootstrapResult> CreateAsync(
        CommunityIdentityPersistenceIntentConfiguration intent,
        IProtectedConfigurationReferenceResolver resolver,
        TimeSpan resolutionTimeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(resolver);
        if (!CommunityIdentityPersistenceIntentValidator.IsValid(intent))
        {
            return Invalid(CommunityIdentityRepositoryBootstrapFailure.InvalidIntent);
        }

        var secret = await BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                intent.ConnectionReference!,
                resolutionTimeout,
                cancellationToken)
            .ConfigureAwait(false);
        if (secret is null)
        {
            return Invalid(
                CommunityIdentityRepositoryBootstrapFailure.ConnectionSecretUnavailable);
        }

        using (secret)
        {
            var build = CommunityPostgreSqlDataSourceFactory.Build(secret, intent);
            if (!build.IsValid || build.Handle is null)
            {
                return Invalid(MapFailure(build.Failure));
            }

            return new CommunityIdentityRepositoryBootstrapResult(
                true,
                CommunityIdentityRepositoryBootstrapFailure.None,
                CommunityIdentityRepositoryComposition.Create(build.Handle));
        }
    }

    private static CommunityIdentityRepositoryBootstrapFailure MapFailure(
        CommunityPostgreSqlDataSourceBuildFailure failure) =>
        failure switch
        {
            CommunityPostgreSqlDataSourceBuildFailure.InvalidIntent =>
                CommunityIdentityRepositoryBootstrapFailure.InvalidIntent,
            CommunityPostgreSqlDataSourceBuildFailure.InvalidPayload =>
                CommunityIdentityRepositoryBootstrapFailure.InvalidConnectionPayload,
            CommunityPostgreSqlDataSourceBuildFailure.ProviderRejected =>
                CommunityIdentityRepositoryBootstrapFailure.ProviderRejected,
            _ => CommunityIdentityRepositoryBootstrapFailure.ProviderRejected,
        };

    private static CommunityIdentityRepositoryBootstrapResult Invalid(
        CommunityIdentityRepositoryBootstrapFailure failure) =>
        new(false, failure, null);
}
