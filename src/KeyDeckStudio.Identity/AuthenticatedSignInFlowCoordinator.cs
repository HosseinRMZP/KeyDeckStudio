namespace KeyDeckStudio.Identity;

/// <summary>
/// Joins already authenticated email and external-identity outcomes to the
/// single owned sign-in completion boundary.
/// </summary>
internal sealed class AuthenticatedSignInFlowCoordinator
{
    private readonly IEmailSignInAccountReader emailAccountReader;
    private readonly AuthenticatedSignInCompletionCoordinator completion;

    internal AuthenticatedSignInFlowCoordinator(
        IEmailSignInAccountReader emailAccountReader,
        IAuthenticatedTokenPairService tokenService)
    {
        ArgumentNullException.ThrowIfNull(emailAccountReader);
        ArgumentNullException.ThrowIfNull(tokenService);
        this.emailAccountReader = emailAccountReader;
        completion = new AuthenticatedSignInCompletionCoordinator(tokenService);
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult>
        CompleteEmailAsync(
            EmailSignInResult signIn,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
    {
        var lease = await AuthenticatedAccountLeaseAdapters.FromEmailAsync(
            signIn,
            authenticatedAt,
            emailAccountReader,
            cancellationToken).ConfigureAwait(false);
        return lease is null
            ? AuthenticatedSignInCompletionResult.Failed()
            : await completion.CompleteAsync(
                lease,
                cancellationToken).ConfigureAwait(false);
    }

    internal ValueTask<AuthenticatedSignInCompletionResult>
        CompleteExternalIdentityAsync(
            CreateOrLinkIdentityResult result,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var lease = AuthenticatedAccountLeaseAdapters.FromExternalIdentity(
            result,
            authenticatedAt);
        return lease is null
            ? ValueTask.FromResult(
                AuthenticatedSignInCompletionResult.Failed())
            : completion.CompleteAsync(lease, cancellationToken);
    }
}
