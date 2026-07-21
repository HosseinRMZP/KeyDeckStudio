using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class CreatorProfileReadPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DisabledCapabilitiesDenyBeforeVisibility()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);

        var result = CreatorProfileReadPolicy.Evaluate(
            CreatorProfileReadCapabilities.Disabled,
            CreateAccount(aggregate),
            aggregate,
            Anonymous());

        Assert.False(result.Allowed);
        Assert.Equal(CreatorProfileReadStopReason.AccountsDisabled, result.StopReason);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Community]);
    }

    [Fact]
    public void ActiveOwnerCanReadPrivateProfileWithoutPublicCommunityGate()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Private);
        var capabilities = new CreatorProfileReadCapabilities(1, AccountsEnabled: true, CommunityEnabled: false);
        var context = new CreatorProfileReadContext(
            1,
            CreatorProfileViewerKind.Authenticated,
            aggregate.Profile.UserAccountId);

        var result = CreatorProfileReadPolicy.Evaluate(
            capabilities,
            CreateAccount(aggregate),
            aggregate,
            context);

        Assert.True(result.Allowed);
        Assert.True(result.IsOwner);
        Assert.False(result.CanCreatePublicProjection);
    }

    [Fact]
    public void PublicReadRequiresBothAccountsAndCommunityGates()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var result = CreatorProfileReadPolicy.Evaluate(
            new CreatorProfileReadCapabilities(1, AccountsEnabled: true, CommunityEnabled: false),
            CreateAccount(aggregate),
            aggregate,
            Anonymous());

        Assert.False(result.Allowed);
        Assert.Equal(CreatorProfileReadStopReason.CommunityDisabled, result.StopReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PublicProfileAllowsAnonymousOrAuthenticatedNonOwner(bool authenticated)
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var context = authenticated
            ? new CreatorProfileReadContext(1, CreatorProfileViewerKind.Authenticated, Guid.NewGuid())
            : Anonymous();

        var result = CreatorProfileReadPolicy.Evaluate(
            Enabled(),
            CreateAccount(aggregate),
            aggregate,
            context);

        Assert.True(result.Allowed);
        Assert.False(result.IsOwner);
        Assert.True(result.CanCreatePublicProjection);
    }

    [Fact]
    public void PrivateProfileDeniesNonOwner()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Private);
        var result = CreatorProfileReadPolicy.Evaluate(
            Enabled(),
            CreateAccount(aggregate),
            aggregate,
            Anonymous());

        Assert.False(result.Allowed);
        Assert.Equal(CreatorProfileReadStopReason.PrivateProfile, result.StopReason);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public void UnavailableAccountDeniesOwnerAndPublic(UserAccountStatus status)
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var account = CreateAccount(aggregate) with { Status = status };
        var owner = new CreatorProfileReadContext(
            1,
            CreatorProfileViewerKind.Authenticated,
            aggregate.Profile.UserAccountId);

        var result = CreatorProfileReadPolicy.Evaluate(Enabled(), account, aggregate, owner);

        Assert.False(result.Allowed);
        Assert.Equal(CreatorProfileReadStopReason.AccountUnavailable, result.StopReason);
    }

    [Fact]
    public void PublicProjectionExcludesOwnershipRevisionAndOptionalFieldsByDefault()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var decision = CreatorProfileReadPolicy.Evaluate(
            Enabled(), CreateAccount(aggregate), aggregate, Anonymous());
        var disclosure = new CreatorProfileDisclosurePreferences(
            1,
            aggregate.Profile.UserAccountId,
            ShowCountry: false,
            ShowSocialLinks: false,
            Now);

        var projection = CreatorProfileReadPolicy.CreatePublicProjection(decision, aggregate, disclosure);
        var propertyNames = typeof(CreatorProfilePublicProjection)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.Null(projection.CountryCode);
        Assert.Empty(projection.SocialLinks);
        Assert.Equal(aggregate.Counters.FollowerCount, projection.FollowerCount);
        Assert.DoesNotContain("UserAccountId", propertyNames);
        Assert.DoesNotContain("OwnerId", propertyNames);
        Assert.DoesNotContain("Revision", propertyNames);
    }

    [Fact]
    public void ExplicitDisclosureIncludesCountryAndSnapshotsSocialLinks()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var decision = CreatorProfileReadPolicy.Evaluate(
            Enabled(), CreateAccount(aggregate), aggregate, Anonymous());
        var disclosure = new CreatorProfileDisclosurePreferences(
            1,
            aggregate.Profile.UserAccountId,
            ShowCountry: true,
            ShowSocialLinks: true,
            Now);

        var projection = CreatorProfileReadPolicy.CreatePublicProjection(decision, aggregate, disclosure);

        Assert.Equal("IR", projection.CountryCode);
        Assert.Single(projection.SocialLinks);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<CreatorSocialLink>)projection.SocialLinks).Add(
                new CreatorSocialLink("Other", new Uri("https://other.example.test"))));
    }

    [Fact]
    public void DecisionCannotBeReusedForAnotherRevisionOrOwner()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var decision = CreatorProfileReadPolicy.Evaluate(
            Enabled(), CreateAccount(aggregate), aggregate, Anonymous());
        var disclosure = new CreatorProfileDisclosurePreferences(
            1,
            aggregate.Profile.UserAccountId,
            true,
            true,
            Now);

        Assert.Throws<InvalidOperationException>(() => CreatorProfileReadPolicy.CreatePublicProjection(
            decision,
            aggregate with { Revision = aggregate.Revision + 1 },
            disclosure));
        Assert.Throws<InvalidOperationException>(() => CreatorProfileReadPolicy.CreatePublicProjection(
            decision,
            aggregate,
            disclosure with { UserAccountId = Guid.NewGuid() }));
    }

    [Fact]
    public void InvalidViewerAndMismatchedOwnershipFailClosed()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var anonymousWithId = new CreatorProfileReadContext(
            1,
            CreatorProfileViewerKind.Anonymous,
            Guid.NewGuid());
        var mismatchedAccount = CreateAccount(aggregate) with { Id = Guid.NewGuid() };

        Assert.Throws<ArgumentException>(() => CreatorProfileReadPolicy.Evaluate(
            Enabled(), CreateAccount(aggregate), aggregate, anonymousWithId));
        Assert.Throws<ArgumentException>(() => CreatorProfileReadPolicy.Evaluate(
            Enabled(), mismatchedAccount, aggregate, Anonymous()));
    }

    [Fact]
    public void DiagnosticsRedactViewerTargetAndProfileDetails()
    {
        var aggregate = CreateAggregate(CreatorProfileVisibility.Public);
        var context = new CreatorProfileReadContext(
            1,
            CreatorProfileViewerKind.Authenticated,
            Guid.NewGuid());
        var decision = CreatorProfileReadPolicy.Evaluate(
            Enabled(), CreateAccount(aggregate), aggregate, context);
        var projection = CreatorProfileReadPolicy.CreatePublicProjection(
            decision,
            aggregate,
            new CreatorProfileDisclosurePreferences(1, aggregate.Profile.UserAccountId, true, true, Now));

        Assert.DoesNotContain(context.ViewerAccountId!.Value.ToString(), context.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(aggregate.Profile.UserAccountId.ToString(), decision.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(aggregate.Profile.Bio!, projection.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(aggregate.Assets.AvatarMediaAssetId!.Value.ToString(), projection.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(aggregate.Profile.SocialLinks[0].Url.OriginalString, projection.ToString(), StringComparison.Ordinal);
    }

    private static CreatorProfileReadCapabilities Enabled() =>
        new(1, AccountsEnabled: true, CommunityEnabled: true);

    private static CreatorProfileReadContext Anonymous() =>
        new(1, CreatorProfileViewerKind.Anonymous, null);

    private static UserAccount CreateAccount(CreatorProfileAggregate aggregate) =>
        new(1, aggregate.Profile.UserAccountId, UserAccountStatus.Active, Now, Now);

    private static CreatorProfileAggregate CreateAggregate(CreatorProfileVisibility visibility)
    {
        var accountId = Guid.NewGuid();
        var profile = new CreatorProfile(
            1,
            accountId,
            "creator_public",
            "Creator",
            "Public creator biography",
            "IR",
            "fa-IR",
            visibility,
            Array.AsReadOnly(new[]
            {
                new CreatorSocialLink("Website", new Uri("https://creator.example.test")),
            }),
            Now,
            Now);
        return new(
            1,
            profile,
            new CreatorProfileAssetReferences(1, accountId, Guid.NewGuid(), Guid.NewGuid(), Now),
            new CreatorProfileCounters(1, accountId, 10, 5, 3, Now),
            Revision: 7);
    }
}
