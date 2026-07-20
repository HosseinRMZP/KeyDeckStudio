using System.Collections.ObjectModel;

namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryCreatorProfileRepository : ICreatorProfileRepository
{
    private readonly object sync = new();
    private Dictionary<Guid, CreatorProfileAggregate> profiles = [];
    private Dictionary<string, Guid> usernames = new(StringComparer.Ordinal);
    private bool failNextCommit;

    public void InjectNextCommitFailure()
    {
        lock (sync)
        {
            failNextCommit = true;
        }
    }

    public ValueTask<CreatorProfileAggregate?> FindByAccountAsync(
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
            profiles.TryGetValue(userAccountId, out var aggregate);
            return ValueTask.FromResult(aggregate);
        }
    }

    public ValueTask<CreatorProfileAggregate?> FindByUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CreatorProfileContractValidator.ValidateNormalizedUsername(normalizedUsername);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var aggregate = usernames.TryGetValue(normalizedUsername, out var accountId)
                ? profiles[accountId]
                : null;
            return ValueTask.FromResult(aggregate);
        }
    }

    public ValueTask<CreatorProfileWriteResult> CreateAsync(
        CreateCreatorProfileCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Profile);
        var safeCommand = command with { Profile = Snapshot(command.Profile) };
        CreatorProfileContractValidator.Validate(safeCommand);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (profiles.ContainsKey(safeCommand.Profile.UserAccountId))
            {
                return Result(CreatorProfileWriteStatus.AlreadyExists);
            }

            if (usernames.ContainsKey(safeCommand.Profile.Username))
            {
                return Result(CreatorProfileWriteStatus.UsernameConflict);
            }

            var profile = safeCommand.Profile;
            var aggregate = new CreatorProfileAggregate(
                1,
                profile,
                safeCommand.Assets,
                new CreatorProfileCounters(
                    1,
                    profile.UserAccountId,
                    FollowerCount: 0,
                    FollowingCount: 0,
                    UploadCount: 0,
                    profile.CreatedAt),
                Revision: 1);
            CreatorProfileContractValidator.Validate(aggregate);
            var nextProfiles = new Dictionary<Guid, CreatorProfileAggregate>(profiles)
            {
                [profile.UserAccountId] = aggregate,
            };
            var nextUsernames = new Dictionary<string, Guid>(usernames, StringComparer.Ordinal)
            {
                [profile.Username] = profile.UserAccountId,
            };
            Commit(nextProfiles, nextUsernames);
            return Result(CreatorProfileWriteStatus.Created, aggregate);
        }
    }

    public ValueTask<CreatorProfileWriteResult> UpdateAsync(
        UpdateCreatorProfileCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Fields);
        ArgumentNullException.ThrowIfNull(command.Fields.SocialLinks);
        var safeFields = command.Fields with
        {
            SocialLinks = new ReadOnlyCollection<CreatorSocialLink>([.. command.Fields.SocialLinks]),
        };
        var safeCommand = command with { Fields = safeFields };
        CreatorProfileContractValidator.Validate(safeCommand);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!profiles.TryGetValue(safeCommand.UserAccountId, out var existing))
            {
                return Result(CreatorProfileWriteStatus.NotFound);
            }

            CreatorProfileContractValidator.Validate(existing);
            if (existing.Revision != safeCommand.ExpectedRevision)
            {
                return Result(CreatorProfileWriteStatus.RevisionConflict);
            }

            if (safeCommand.UpdatedAt <= existing.Profile.UpdatedAt)
            {
                throw new ArgumentException("Profile updates must advance UTC time.", nameof(command));
            }

            if (usernames.TryGetValue(safeCommand.Fields.Username, out var usernameOwner) &&
                usernameOwner != safeCommand.UserAccountId)
            {
                return Result(CreatorProfileWriteStatus.UsernameConflict);
            }

            var updatedProfile = Snapshot(existing.Profile with
            {
                Username = safeCommand.Fields.Username,
                DisplayName = safeCommand.Fields.DisplayName,
                Bio = safeCommand.Fields.Bio,
                CountryCode = safeCommand.Fields.CountryCode,
                PreferredLanguage = safeCommand.Fields.PreferredLanguage,
                Visibility = safeCommand.Fields.Visibility,
                SocialLinks = safeCommand.Fields.SocialLinks,
                UpdatedAt = safeCommand.UpdatedAt,
            });
            var aggregate = existing with
            {
                Profile = updatedProfile,
                Assets = safeCommand.Assets,
                Revision = checked(existing.Revision + 1),
            };
            CreatorProfileContractValidator.Validate(aggregate);
            var nextProfiles = new Dictionary<Guid, CreatorProfileAggregate>(profiles)
            {
                [safeCommand.UserAccountId] = aggregate,
            };
            var nextUsernames = new Dictionary<string, Guid>(usernames, StringComparer.Ordinal);
            nextUsernames.Remove(existing.Profile.Username);
            nextUsernames[updatedProfile.Username] = safeCommand.UserAccountId;
            Commit(nextProfiles, nextUsernames);
            return Result(CreatorProfileWriteStatus.Updated, aggregate);
        }
    }

    private void Commit(
        Dictionary<Guid, CreatorProfileAggregate> nextProfiles,
        Dictionary<string, Guid> nextUsernames)
    {
        if (failNextCommit)
        {
            failNextCommit = false;
            throw new InvalidOperationException("Injected profile commit failure.");
        }

        profiles = nextProfiles;
        usernames = nextUsernames;
    }

    private static CreatorProfile Snapshot(CreatorProfile profile) =>
        profile with
        {
            SocialLinks = new ReadOnlyCollection<CreatorSocialLink>([.. profile.SocialLinks]),
        };

    private static ValueTask<CreatorProfileWriteResult> Result(
        CreatorProfileWriteStatus status,
        CreatorProfileAggregate? aggregate = null) =>
        ValueTask.FromResult(new CreatorProfileWriteResult(status, aggregate));
}
