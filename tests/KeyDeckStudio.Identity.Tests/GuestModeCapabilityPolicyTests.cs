namespace KeyDeckStudio.Identity.Tests;

public sealed class GuestModeCapabilityPolicyTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(GuestModeOperation.LocalAutomation)]
    [InlineData(GuestModeOperation.LocalMedia)]
    [InlineData(GuestModeOperation.LocalPlaylist)]
    [InlineData(GuestModeOperation.KeyboardPersonalization)]
    public void GuestCanAlwaysUseLocalProductOperations(GuestModeOperation operation)
    {
        var decision = GuestModeCapabilityPolicy.Evaluate(
            GuestModeCapabilities.Disabled,
            Guest(),
            operation,
            account: null);

        Assert.True(decision.Allowed);
        Assert.Equal(GuestModeStopReason.None, decision.StopReason);
    }

    [Theory]
    [InlineData(GuestModeOperation.CloudBackup)]
    [InlineData(GuestModeOperation.CloudSync)]
    [InlineData(GuestModeOperation.CommunityDownload)]
    [InlineData(GuestModeOperation.PrivateUpload)]
    [InlineData(GuestModeOperation.PublicPublishing)]
    [InlineData(GuestModeOperation.SocialInteraction)]
    [InlineData(GuestModeOperation.ManagePublicCreatorProfile)]
    public void DisabledDefaultsRejectEveryRemoteOperation(
        GuestModeOperation operation)
    {
        var decision = GuestModeCapabilityPolicy.Evaluate(
            GuestModeCapabilities.Disabled,
            Guest(),
            operation,
            account: null);

        Assert.False(decision.Allowed);
        Assert.Equal(GuestModeStopReason.AccountsDisabled, decision.StopReason);
    }

    [Theory]
    [InlineData(GuestModeOperation.CloudSync)]
    [InlineData(GuestModeOperation.CommunityDownload)]
    [InlineData(GuestModeOperation.PrivateUpload)]
    [InlineData(GuestModeOperation.PublicPublishing)]
    [InlineData(GuestModeOperation.SocialInteraction)]
    public void EachRemoteOperationRequiresItsIndependentGate(
        GuestModeOperation operation)
    {
        var account = Account();
        var capabilities = Enabled() with
        {
            CommunityEnabled = operation is not
                GuestModeOperation.CommunityDownload and not
                GuestModeOperation.PublicPublishing and not
                GuestModeOperation.SocialInteraction,
            UploadsEnabled = operation is not
                GuestModeOperation.PrivateUpload and not
                GuestModeOperation.PublicPublishing,
            SocialFeaturesEnabled =
                operation != GuestModeOperation.SocialInteraction,
            CloudSyncEnabled = operation != GuestModeOperation.CloudSync,
        };

        var decision = GuestModeCapabilityPolicy.Evaluate(
            capabilities,
            Authenticated(account.Id),
            operation,
            account);

        Assert.False(decision.Allowed);
        Assert.Equal(GuestModeStopReason.CapabilityDisabled, decision.StopReason);
    }

    [Fact]
    public void GuestCannotUseRemoteOperationEvenWhenAllFlagsAreEnabled()
    {
        var decision = GuestModeCapabilityPolicy.Evaluate(
            Enabled(),
            Guest(),
            GuestModeOperation.CloudBackup,
            account: null);

        Assert.False(decision.Allowed);
        Assert.Equal(GuestModeStopReason.AuthenticationRequired, decision.StopReason);
    }

    [Fact]
    public void ActiveAuthenticatedOwnerCanUseEveryEnabledRemoteOperation()
    {
        var account = Account();
        foreach (var operation in Enum.GetValues<GuestModeOperation>()
                     .Where(operation => operation > GuestModeOperation.KeyboardPersonalization))
        {
            var decision = GuestModeCapabilityPolicy.Evaluate(
                Enabled(),
                Authenticated(account.Id),
                operation,
                account);

            Assert.True(decision.Allowed);
        }
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public void UnavailableAccountCannotUseRemoteOperations(UserAccountStatus status)
    {
        var account = Account(status);

        var decision = GuestModeCapabilityPolicy.Evaluate(
            Enabled(),
            Authenticated(account.Id),
            GuestModeOperation.CloudBackup,
            account);

        Assert.False(decision.Allowed);
        Assert.Equal(GuestModeStopReason.AccountUnavailable, decision.StopReason);
    }

    [Fact]
    public void MismatchedAccountFailsClosed()
    {
        var decision = GuestModeCapabilityPolicy.Evaluate(
            Enabled(),
            Authenticated(Guid.NewGuid()),
            GuestModeOperation.PrivateUpload,
            Account());

        Assert.False(decision.Allowed);
        Assert.Equal(GuestModeStopReason.AuthenticationRequired, decision.StopReason);
    }

    [Fact]
    public void InconsistentCallerEvidenceIsRejected()
    {
        Assert.Throws<ArgumentException>(
            () => GuestModeCapabilityPolicy.Evaluate(
                Enabled(),
                new GuestModeCallerContext(
                    1,
                    CreatorProfileViewerKind.Anonymous,
                    Guid.NewGuid()),
                GuestModeOperation.LocalAutomation,
                account: null));
    }

    private static GuestModeCapabilities Enabled() =>
        new(1, true, true, true, true, true);

    private static GuestModeCallerContext Guest() =>
        new(1, CreatorProfileViewerKind.Anonymous, null);

    private static GuestModeCallerContext Authenticated(Guid accountId) =>
        new(1, CreatorProfileViewerKind.Authenticated, accountId);

    private static UserAccount Account(
        UserAccountStatus status = UserAccountStatus.Active) =>
        new(1, Guid.NewGuid(), status, Now.AddDays(-1), Now);
}
