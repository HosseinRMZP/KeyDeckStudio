namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryCreatorProfileDisclosurePreferenceRepository :
    ICreatorProfileDisclosurePreferenceRepository
{
    private readonly object sync = new();
    private Dictionary<Guid, CreatorProfileDisclosurePreferenceState> preferences = [];
    private bool failNextCommit;

    public void InjectNextCommitFailure()
    {
        lock (sync)
        {
            failNextCommit = true;
        }
    }

    public ValueTask<CreatorProfileDisclosurePreferenceState?> FindByAccountAsync(
        Guid userAccountId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userAccountId == Guid.Empty)
        {
            throw new ArgumentException("Account ID cannot be empty.", nameof(userAccountId));
        }

        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            preferences.TryGetValue(userAccountId, out var value);
            return ValueTask.FromResult(value);
        }
    }

    public ValueTask<CreatorProfileDisclosureWriteResult> CreateAsync(
        CreatorProfileDisclosureMutationContext context,
        CreateCreatorProfileDisclosurePreferencesCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CreatorProfileDisclosureContractValidator.Validate(context);
        CreatorProfileDisclosureContractValidator.Validate(command);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsOwner(context, command.UserAccountId))
            {
                return Result(CreatorProfileDisclosureWriteStatus.NotAuthorized);
            }

            if (preferences.ContainsKey(command.UserAccountId))
            {
                return Result(CreatorProfileDisclosureWriteStatus.AlreadyExists);
            }

            var value = new CreatorProfileDisclosurePreferenceState(
                command.Version,
                command.UserAccountId,
                command.ShowCountry,
                command.ShowSocialLinks,
                Revision: 1,
                command.CreatedAt,
                command.CreatedAt);
            CreatorProfileDisclosureContractValidator.Validate(value);
            Commit(new Dictionary<Guid, CreatorProfileDisclosurePreferenceState>(preferences)
            {
                [command.UserAccountId] = value,
            });
            return Result(CreatorProfileDisclosureWriteStatus.Created, value);
        }
    }

    public ValueTask<CreatorProfileDisclosureWriteResult> UpdateAsync(
        CreatorProfileDisclosureMutationContext context,
        UpdateCreatorProfileDisclosurePreferencesCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CreatorProfileDisclosureContractValidator.Validate(context);
        CreatorProfileDisclosureContractValidator.Validate(command);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsOwner(context, command.UserAccountId))
            {
                return Result(CreatorProfileDisclosureWriteStatus.NotAuthorized);
            }

            if (!preferences.TryGetValue(command.UserAccountId, out var existing))
            {
                return Result(CreatorProfileDisclosureWriteStatus.NotFound);
            }

            CreatorProfileDisclosureContractValidator.Validate(existing);
            if (existing.Revision != command.ExpectedRevision)
            {
                return Result(CreatorProfileDisclosureWriteStatus.RevisionConflict);
            }

            if (command.UpdatedAt <= existing.UpdatedAt)
            {
                throw new ArgumentException("Preference updates must advance UTC time.", nameof(command));
            }

            var updated = existing with
            {
                ShowCountry = command.ShowCountry,
                ShowSocialLinks = command.ShowSocialLinks,
                Revision = checked(existing.Revision + 1),
                UpdatedAt = command.UpdatedAt,
            };
            CreatorProfileDisclosureContractValidator.Validate(updated);
            Commit(new Dictionary<Guid, CreatorProfileDisclosurePreferenceState>(preferences)
            {
                [command.UserAccountId] = updated,
            });
            return Result(CreatorProfileDisclosureWriteStatus.Updated, updated);
        }
    }

    private static bool IsOwner(CreatorProfileDisclosureMutationContext context, Guid ownerId) =>
        context.CallerKind == CreatorProfileViewerKind.Authenticated &&
        context.AuthenticatedAccountId == ownerId;

    private void Commit(Dictionary<Guid, CreatorProfileDisclosurePreferenceState> next)
    {
        if (failNextCommit)
        {
            failNextCommit = false;
            throw new InvalidOperationException("Injected disclosure-preference commit failure.");
        }

        preferences = next;
    }

    private static ValueTask<CreatorProfileDisclosureWriteResult> Result(
        CreatorProfileDisclosureWriteStatus status,
        CreatorProfileDisclosurePreferenceState? value = null) =>
        ValueTask.FromResult(new CreatorProfileDisclosureWriteResult(status, value));
}
