namespace KeyDeckStudio.Identity.Tests;

public sealed class CreatorProfileContractsTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExistingCreatorProfileConstructorRemainsCompatible()
    {
        var constructor = Assert.Single(typeof(CreatorProfile).GetConstructors());

        Assert.Equal(11, constructor.GetParameters().Length);
        Assert.DoesNotContain(typeof(CreatorProfile).GetProperties(), property =>
            property.Name.Contains("Avatar", StringComparison.Ordinal) ||
            property.Name.Contains("FollowerCount", StringComparison.Ordinal));
    }

    [Fact]
    public void AdditiveAssetsAndCountersValidateWithoutPathsOrUrls()
    {
        var accountId = Guid.NewGuid();
        var assets = new CreatorProfileAssetReferences(1, accountId, Guid.NewGuid(), null, Now);
        var counters = new CreatorProfileCounters(1, accountId, 10, 5, 3, Now);
        var assetProperties = typeof(CreatorProfileAssetReferences)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        CreatorProfileContractValidator.Validate(assets);
        CreatorProfileContractValidator.Validate(counters);

        Assert.DoesNotContain(assets.AvatarMediaAssetId!.Value.ToString(), assets.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(assetProperties, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase));
        Assert.Throws<ArgumentException>(() => CreatorProfileContractValidator.Validate(
            assets with { AvatarMediaAssetId = Guid.Empty }));
        Assert.Throws<ArgumentException>(() => CreatorProfileContractValidator.Validate(
            counters with { FollowerCount = -1 }));
    }

    [Fact]
    public void ClientWriteContractsCannotAuthorProjectedCounters()
    {
        var propertyNames = new[]
        {
            typeof(CreateCreatorProfileCommand),
            typeof(UpdateCreatorProfileCommand),
            typeof(CreatorProfileEditableFields),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();
        var repositoryMethods = typeof(ICreatorProfileRepository)
            .GetMethods()
            .Select(method => method.Name)
            .ToArray();

        Assert.DoesNotContain(propertyNames, name =>
            name.EndsWith("Count", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Counter", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(repositoryMethods, name => name.Contains("Counter", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ConcurrentCreateHasOneExactUsernameWinner()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var first = CreateCommand(Guid.NewGuid(), "creator_one");
        var second = CreateCommand(Guid.NewGuid(), "creator_one");

        var results = await Task.WhenAll(
            repository.CreateAsync(first, CancellationToken.None).AsTask(),
            repository.CreateAsync(second, CancellationToken.None).AsTask());

        Assert.Single(results, result => result.Status == CreatorProfileWriteStatus.Created);
        Assert.Single(results, result => result.Status == CreatorProfileWriteStatus.UsernameConflict);
        var stored = await repository.FindByUsernameAsync("creator_one", CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(1, stored.Revision);
        Assert.Equal(0, stored.Counters.FollowerCount);
    }

    [Fact]
    public async Task ConcurrentUpdateHasOneRevisionWinner()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var created = await repository.CreateAsync(
            CreateCommand(Guid.NewGuid(), "creator_start"),
            CancellationToken.None);
        var first = CreateUpdate(created.Aggregate!, "creator_first", Now.AddSeconds(1));
        var second = CreateUpdate(created.Aggregate!, "creator_second", Now.AddSeconds(1));

        var results = await Task.WhenAll(
            repository.UpdateAsync(first, CancellationToken.None).AsTask(),
            repository.UpdateAsync(second, CancellationToken.None).AsTask());

        Assert.Single(results, result => result.Status == CreatorProfileWriteStatus.Updated);
        Assert.Single(results, result => result.Status == CreatorProfileWriteStatus.RevisionConflict);
        var stored = await repository.FindByAccountAsync(created.Aggregate!.Profile.UserAccountId, CancellationToken.None);
        Assert.Equal(2, stored?.Revision);
    }

    [Fact]
    public async Task UsernameChangeReleasesOldReservationAndProtectsNewOne()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var accountId = Guid.NewGuid();
        var created = await repository.CreateAsync(
            CreateCommand(accountId, "creator_old"),
            CancellationToken.None);

        var updated = await repository.UpdateAsync(
            CreateUpdate(created.Aggregate!, "creator_new", Now.AddSeconds(1)),
            CancellationToken.None);
        var oldName = await repository.CreateAsync(
            CreateCommand(Guid.NewGuid(), "creator_old", Now.AddSeconds(2)),
            CancellationToken.None);
        var newName = await repository.CreateAsync(
            CreateCommand(Guid.NewGuid(), "creator_new", Now.AddSeconds(2)),
            CancellationToken.None);

        Assert.Equal(CreatorProfileWriteStatus.Updated, updated.Status);
        Assert.Equal(CreatorProfileWriteStatus.Created, oldName.Status);
        Assert.Equal(CreatorProfileWriteStatus.UsernameConflict, newName.Status);
    }

    [Fact]
    public async Task CancellationBeforeCreateLeavesRepositoryUnchanged()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var command = CreateCommand(Guid.NewGuid(), "creator_cancel");
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await repository.CreateAsync(command, source.Token));

        Assert.Null(await repository.FindByAccountAsync(command.Profile.UserAccountId, CancellationToken.None));
        Assert.Null(await repository.FindByUsernameAsync(command.Profile.Username, CancellationToken.None));
    }

    [Fact]
    public async Task CancellationBeforeUpdatePreservesRevisionAndUsername()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var created = await repository.CreateAsync(
            CreateCommand(Guid.NewGuid(), "creator_before_cancel"),
            CancellationToken.None);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await repository.UpdateAsync(
                CreateUpdate(created.Aggregate!, "creator_after_cancel", Now.AddSeconds(1)),
                source.Token));

        var stored = await repository.FindByAccountAsync(
            created.Aggregate!.Profile.UserAccountId,
            CancellationToken.None);
        Assert.Equal("creator_before_cancel", stored?.Profile.Username);
        Assert.Equal(1, stored?.Revision);
    }

    [Fact]
    public async Task InjectedCreateFailureRollsBackAccountAndUsername()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var command = CreateCommand(Guid.NewGuid(), "creator_rollback");
        repository.InjectNextCommitFailure();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.CreateAsync(command, CancellationToken.None));

        Assert.Null(await repository.FindByAccountAsync(command.Profile.UserAccountId, CancellationToken.None));
        Assert.Null(await repository.FindByUsernameAsync(command.Profile.Username, CancellationToken.None));
        Assert.Equal(
            CreatorProfileWriteStatus.Created,
            (await repository.CreateAsync(command, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task InjectedUpdateFailurePreservesProfileAndUsernameReservation()
    {
        var repository = new InMemoryCreatorProfileRepository();
        var created = await repository.CreateAsync(
            CreateCommand(Guid.NewGuid(), "creator_stable"),
            CancellationToken.None);
        repository.InjectNextCommitFailure();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.UpdateAsync(
                CreateUpdate(created.Aggregate!, "creator_failed", Now.AddSeconds(1)),
                CancellationToken.None));

        var stored = await repository.FindByAccountAsync(
            created.Aggregate!.Profile.UserAccountId,
            CancellationToken.None);
        Assert.Equal("creator_stable", stored?.Profile.Username);
        Assert.Equal(1, stored?.Revision);
        Assert.Null(await repository.FindByUsernameAsync("creator_failed", CancellationToken.None));
    }

    [Fact]
    public async Task RepositorySnapshotsMutableSocialLinkInput()
    {
        var links = new List<CreatorSocialLink>
        {
            new("Website", new Uri("https://creator.example.test")),
        };
        var accountId = Guid.NewGuid();
        var command = CreateCommand(accountId, "creator_snapshot");
        command = command with
        {
            Profile = command.Profile with { SocialLinks = links },
        };
        var repository = new InMemoryCreatorProfileRepository();
        await repository.CreateAsync(command, CancellationToken.None);

        links.Clear();
        var stored = await repository.FindByAccountAsync(accountId, CancellationToken.None);

        Assert.Single(stored!.Profile.SocialLinks);
    }

    [Fact]
    public void InvalidOwnershipRevisionAndUsernameFailClosed()
    {
        var command = CreateCommand(Guid.NewGuid(), "creator_valid");
        var fields = CreateFields("CreatorUpper");
        var update = new UpdateCreatorProfileCommand(
            1,
            command.Profile.UserAccountId,
            0,
            fields,
            command.Assets,
            Now);

        Assert.Throws<ArgumentException>(() => CreatorProfileContractValidator.Validate(
            command with { Assets = command.Assets with { UserAccountId = Guid.NewGuid() } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreatorProfileContractValidator.Validate(update));
        Assert.Throws<ArgumentException>(() => CreatorProfileContractValidator.ValidateNormalizedUsername("CreatorUpper"));
    }

    private static CreateCreatorProfileCommand CreateCommand(
        Guid accountId,
        string username,
        DateTimeOffset? createdAt = null)
    {
        var timestamp = createdAt ?? Now;
        var profile = new CreatorProfile(
            1,
            accountId,
            username,
            "Creator",
            "Profile bio",
            "IR",
            "fa-IR",
            CreatorProfileVisibility.Private,
            Array.Empty<CreatorSocialLink>(),
            timestamp,
            timestamp);
        return new(
            1,
            profile,
            new CreatorProfileAssetReferences(1, accountId, null, null, timestamp));
    }

    private static UpdateCreatorProfileCommand CreateUpdate(
        CreatorProfileAggregate aggregate,
        string username,
        DateTimeOffset updatedAt) =>
        new(
            1,
            aggregate.Profile.UserAccountId,
            aggregate.Revision,
            CreateFields(username),
            aggregate.Assets with { UpdatedAt = updatedAt },
            updatedAt);

    private static CreatorProfileEditableFields CreateFields(string username) =>
        new(
            1,
            username,
            "Updated Creator",
            "Updated bio",
            "IR",
            "fa-IR",
            CreatorProfileVisibility.Private,
            Array.Empty<CreatorSocialLink>());
}
