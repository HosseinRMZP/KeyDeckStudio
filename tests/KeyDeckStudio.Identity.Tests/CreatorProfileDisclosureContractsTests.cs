namespace KeyDeckStudio.Identity.Tests;

public sealed class CreatorProfileDisclosureContractsTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task OwnerCanCreatePrivateDefaultsAndUpdateWithRevision()
    {
        var accountId = Guid.NewGuid();
        var repository = new InMemoryCreatorProfileDisclosurePreferenceRepository();

        var created = await repository.CreateAsync(
            Owner(accountId), Create(accountId), CancellationToken.None);
        var updated = await repository.UpdateAsync(
            Owner(accountId),
            new(1, accountId, 1, ShowCountry: true, ShowSocialLinks: false, Now.AddSeconds(1)),
            CancellationToken.None);

        Assert.Equal(CreatorProfileDisclosureWriteStatus.Created, created.Status);
        Assert.False(created.Preferences!.ShowCountry);
        Assert.False(created.Preferences.ShowSocialLinks);
        Assert.Equal(1, created.Preferences.Revision);
        Assert.Equal(CreatorProfileDisclosureWriteStatus.Updated, updated.Status);
        Assert.Equal(2, updated.Preferences!.Revision);
        Assert.True(updated.Preferences.ShowCountry);
    }

    [Fact]
    public async Task AnonymousAndDifferentAccountCannotMutate()
    {
        var accountId = Guid.NewGuid();
        var repository = new InMemoryCreatorProfileDisclosurePreferenceRepository();
        var anonymous = new CreatorProfileDisclosureMutationContext(
            1, CreatorProfileViewerKind.Anonymous, null);

        var anonymousResult = await repository.CreateAsync(
            anonymous, Create(accountId), CancellationToken.None);
        var otherResult = await repository.CreateAsync(
            Owner(Guid.NewGuid()), Create(accountId), CancellationToken.None);

        Assert.Equal(CreatorProfileDisclosureWriteStatus.NotAuthorized, anonymousResult.Status);
        Assert.Equal(CreatorProfileDisclosureWriteStatus.NotAuthorized, otherResult.Status);
        Assert.Null(await repository.FindByAccountAsync(accountId, CancellationToken.None));
    }

    [Fact]
    public async Task ConcurrentCreateAndUpdateHaveSingleWinners()
    {
        var accountId = Guid.NewGuid();
        var repository = new InMemoryCreatorProfileDisclosurePreferenceRepository();
        var createResults = await Task.WhenAll(
            repository.CreateAsync(Owner(accountId), Create(accountId), CancellationToken.None).AsTask(),
            repository.CreateAsync(Owner(accountId), Create(accountId), CancellationToken.None).AsTask());

        var updateResults = await Task.WhenAll(
            repository.UpdateAsync(
                Owner(accountId), new(1, accountId, 1, true, false, Now.AddSeconds(1)), CancellationToken.None).AsTask(),
            repository.UpdateAsync(
                Owner(accountId), new(1, accountId, 1, false, true, Now.AddSeconds(1)), CancellationToken.None).AsTask());

        Assert.Single(createResults, result => result.Status == CreatorProfileDisclosureWriteStatus.Created);
        Assert.Single(createResults, result => result.Status == CreatorProfileDisclosureWriteStatus.AlreadyExists);
        Assert.Single(updateResults, result => result.Status == CreatorProfileDisclosureWriteStatus.Updated);
        Assert.Single(updateResults, result => result.Status == CreatorProfileDisclosureWriteStatus.RevisionConflict);
    }

    [Fact]
    public async Task CancellationAndInjectedFailureLeaveStateUnchanged()
    {
        var accountId = Guid.NewGuid();
        var repository = new InMemoryCreatorProfileDisclosurePreferenceRepository();
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await repository.CreateAsync(Owner(accountId), Create(accountId), source.Token));
        Assert.Null(await repository.FindByAccountAsync(accountId, CancellationToken.None));

        repository.InjectNextCommitFailure();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.CreateAsync(Owner(accountId), Create(accountId), CancellationToken.None));
        Assert.Null(await repository.FindByAccountAsync(accountId, CancellationToken.None));

        await repository.CreateAsync(Owner(accountId), Create(accountId), CancellationToken.None);
        repository.InjectNextCommitFailure();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.UpdateAsync(
                Owner(accountId), new(1, accountId, 1, true, true, Now.AddSeconds(1)), CancellationToken.None));
        var stored = await repository.FindByAccountAsync(accountId, CancellationToken.None);
        Assert.Equal(1, stored!.Revision);
        Assert.False(stored.ShowCountry);
    }

    [Fact]
    public void StoredPreferencesComposeIntoProjectionAndMissingStateIsPrivate()
    {
        var aggregate = CreatePublicAggregate();
        var decision = CreatorProfileReadPolicy.Evaluate(
            new CreatorProfileReadCapabilities(1, true, true),
            new UserAccount(1, aggregate.Profile.UserAccountId, UserAccountStatus.Active, Now, Now),
            aggregate,
            new CreatorProfileReadContext(1, CreatorProfileViewerKind.Anonymous, null));

        var hidden = CreatorProfileReadPolicy.CreatePublicProjectionFromStoredPreferences(
            decision, aggregate, storedPreferences: null);
        var disclosed = CreatorProfileReadPolicy.CreatePublicProjectionFromStoredPreferences(
            decision,
            aggregate,
            new CreatorProfileDisclosurePreferenceState(
                1, aggregate.Profile.UserAccountId, true, true, 3, Now, Now));

        Assert.Null(hidden.CountryCode);
        Assert.Empty(hidden.SocialLinks);
        Assert.Equal("IR", disclosed.CountryCode);
        Assert.Single(disclosed.SocialLinks);
    }

    [Fact]
    public void InvalidContractsAndDiagnosticsFailClosedWithoutIdentifiers()
    {
        var accountId = Guid.NewGuid();
        var context = Owner(accountId);
        var state = new CreatorProfileDisclosurePreferenceState(1, accountId, false, false, 1, Now, Now);

        Assert.Throws<ArgumentException>(() => CreatorProfileDisclosureContractValidator.Validate(
            new CreatorProfileDisclosureMutationContext(1, CreatorProfileViewerKind.Anonymous, accountId)));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreatorProfileDisclosureContractValidator.Validate(
            state with { Revision = 0 }));
        Assert.DoesNotContain(accountId.ToString(), context.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(accountId.ToString(), state.ToString(), StringComparison.Ordinal);
    }

    private static CreatorProfileDisclosureMutationContext Owner(Guid accountId) =>
        new(1, CreatorProfileViewerKind.Authenticated, accountId);

    private static CreateCreatorProfileDisclosurePreferencesCommand Create(Guid accountId) =>
        new(1, accountId, ShowCountry: false, ShowSocialLinks: false, Now);

    private static CreatorProfileAggregate CreatePublicAggregate()
    {
        var accountId = Guid.NewGuid();
        var links = Array.AsReadOnly(new[]
        {
            new CreatorSocialLink("Website", new Uri("https://creator.example.test")),
        });
        var profile = new CreatorProfile(
            1, accountId, "creator_public", "Creator", "Bio", "IR", "fa-IR",
            CreatorProfileVisibility.Public, links, Now, Now);
        return new(
            1,
            profile,
            new CreatorProfileAssetReferences(1, accountId, null, null, Now),
            new CreatorProfileCounters(1, accountId, 0, 0, 0, Now),
            Revision: 1);
    }
}
