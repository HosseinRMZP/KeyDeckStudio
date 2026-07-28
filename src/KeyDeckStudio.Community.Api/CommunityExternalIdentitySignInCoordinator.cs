using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed record CommunityExternalIdentityRegistrationMaterial(
    Guid AccountId,
    Guid IdentityLinkId);

internal interface ICommunityExternalIdentityRegistrationMaterialSource
{
    CommunityExternalIdentityRegistrationMaterial Create();
}

internal interface ICommunityExternalIdentitySignInCompletion
{
    ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CreateOrLinkIdentityResult result,
        DateTimeOffset authenticatedAt,
        CancellationToken cancellationToken);
}

internal interface ICommunityOwnedExternalIdentitySignInCompletion :
    ICommunityExternalIdentitySignInCompletion,
    IAsyncDisposable
{
}

/// <summary>
/// Joins one verified external identity to atomic create-or-link and the common
/// owned authenticated sign-in completion boundary.
/// </summary>
internal sealed class CommunityExternalIdentitySignInCoordinator
{
    private readonly IIdentityWorkflowRepository repository;
    private readonly ICommunityExternalIdentityRegistrationMaterialSource
        materialSource;
    private readonly ICommunityExternalIdentitySignInCompletion completion;

    internal CommunityExternalIdentitySignInCoordinator(
        IIdentityWorkflowRepository repository,
        ICommunityExternalIdentityRegistrationMaterialSource materialSource,
        ICommunityExternalIdentitySignInCompletion completion)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(materialSource);
        ArgumentNullException.ThrowIfNull(completion);
        this.repository = repository;
        this.materialSource = materialSource;
        this.completion = completion;
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        ExternalIdentityKey verifiedIdentity,
        DateTimeOffset authenticatedAt,
        CancellationToken cancellationToken)
    {
        try
        {
            AccountSessionContractValidator.Validate(verifiedIdentity);
            ValidateTimestamp(authenticatedAt);
        }
        catch (ArgumentException)
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }

        cancellationToken.ThrowIfCancellationRequested();
        AccountIdentityLink? existingLink;
        try
        {
            existingLink = await repository.FindIdentityLinkAsync(
                verifiedIdentity,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }

        UserAccount proposedAccount;
        AccountIdentityLink proposedLink;
        if (existingLink is null)
        {
            CommunityExternalIdentityRegistrationMaterial material;
            try
            {
                material = materialSource.Create();
                ValidateMaterial(material);
            }
            catch
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            proposedAccount = new(
                IdentityContractValidator.CurrentVersion,
                material.AccountId,
                UserAccountStatus.Active,
                authenticatedAt,
                authenticatedAt);
            proposedLink = new(
                IdentityContractValidator.CurrentVersion,
                material.IdentityLinkId,
                material.AccountId,
                verifiedIdentity,
                authenticatedAt);
        }
        else
        {
            try
            {
                AccountSessionContractValidator.Validate(existingLink);
                if (!IdentityKeysMatch(
                    existingLink.IdentityKey,
                    verifiedIdentity))
                {
                    return AuthenticatedSignInCompletionResult.Failed();
                }

                proposedAccount = await repository.GetAccountAsync(
                    existingLink.UserAccountId,
                    cancellationToken).ConfigureAwait(false) ??
                    throw new InvalidOperationException(
                        "Linked account is unavailable.");
                IdentityContractValidator.Validate(proposedAccount);
                proposedLink = new(
                    IdentityContractValidator.CurrentVersion,
                    existingLink.Id,
                    existingLink.UserAccountId,
                    verifiedIdentity,
                    authenticatedAt);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }
        }

        var command = new CreateOrLinkIdentityCommand(
            IdentityContractValidator.CurrentVersion,
            proposedAccount,
            proposedLink,
            new AccountLinkRequest(
                IdentityContractValidator.CurrentVersion,
                proposedAccount.Id,
                verifiedIdentity,
                authenticatedAt,
                authenticatedAt));
        CreateOrLinkIdentityResult result;
        try
        {
            IdentityRepositoryContractValidator.Validate(command);
            result = await repository.CreateOrLinkAsync(
                command,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }

        if (!IsAcceptedResult(result, verifiedIdentity, authenticatedAt))
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }

        try
        {
            return await completion.CompleteAsync(
                result,
                authenticatedAt,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }
    }

    private static void ValidateMaterial(
        CommunityExternalIdentityRegistrationMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (material.AccountId == Guid.Empty ||
            material.IdentityLinkId == Guid.Empty ||
            material.AccountId == material.IdentityLinkId)
        {
            throw new ArgumentException(
                "Registration material must contain independent opaque IDs.",
                nameof(material));
        }
    }

    private static void ValidateTimestamp(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero ||
            value < DateTimeOffset.UnixEpoch)
        {
            throw new ArgumentException(
                "Authentication time must be a non-negative UTC value.",
                nameof(value));
        }
    }

    private static bool IdentityKeysMatch(
        ExternalIdentityKey left,
        ExternalIdentityKey right) =>
        string.Equals(
            left.Issuer.OriginalString,
            right.Issuer.OriginalString,
            StringComparison.Ordinal) &&
        string.Equals(left.Subject, right.Subject, StringComparison.Ordinal);

    private static bool IsAcceptedResult(
        CreateOrLinkIdentityResult result,
        ExternalIdentityKey verifiedIdentity,
        DateTimeOffset authenticatedAt)
    {
        if (result.Decision is not (
                AccountLinkDecision.Allowed or
                AccountLinkDecision.AlreadyLinked) ||
            result.Account is null ||
            result.Link is null)
        {
            return false;
        }

        try
        {
            IdentityContractValidator.Validate(result.Account);
            AccountSessionContractValidator.Validate(result.Link);
        }
        catch (ArgumentException)
        {
            return false;
        }

        return result.Account.Status == UserAccountStatus.Active &&
            result.Account.Id == result.Link.UserAccountId &&
            IdentityKeysMatch(result.Link.IdentityKey, verifiedIdentity) &&
            result.Account.CreatedAt <= authenticatedAt &&
            result.Account.UpdatedAt <= authenticatedAt &&
            result.Link.CreatedAt <= authenticatedAt;
    }
}
