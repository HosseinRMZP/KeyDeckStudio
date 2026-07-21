using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityWorkflowCapabilityPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DisabledDefaultsAuthorizeNoWorkflow()
    {
        foreach (var operation in Enum.GetValues<IdentityWorkflowOperation>())
        {
            var account = IsPreAccount(operation) ? null : Account(UserAccountStatus.Active);
            var decision = IdentityWorkflowCapabilityPolicy.Evaluate(
                IdentityWorkflowCapabilities.Disabled, operation, account);

            Assert.False(decision.Allowed);
            Assert.Equal(IdentityWorkflowStopReason.AccountsDisabled, decision.StopReason);
        }

        Assert.All(FutureFeatureDefaults.Values, entry => Assert.False(entry.Value));
    }

    [Theory]
    [InlineData(IdentityWorkflowOperation.LinkExternalIdentity)]
    [InlineData(IdentityWorkflowOperation.UnlinkExternalIdentity)]
    [InlineData(IdentityWorkflowOperation.UpdateCreatorProfile)]
    [InlineData(IdentityWorkflowOperation.UpdateDisclosurePreferences)]
    [InlineData(IdentityWorkflowOperation.RequestAccountDeletion)]
    [InlineData(IdentityWorkflowOperation.RequestAccountDataExport)]
    [InlineData(IdentityWorkflowOperation.CancelAccountDataExport)]
    public void ActiveAccountCanStartOwnerWorkflows(IdentityWorkflowOperation operation)
    {
        var result = IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(), operation, Account(UserAccountStatus.Active));

        Assert.True(result.Allowed);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public void UnavailableAccountsCannotStartUnrelatedWorkflows(UserAccountStatus status)
    {
        var account = Account(status);
        var unrelated = new[]
        {
            IdentityWorkflowOperation.LinkExternalIdentity,
            IdentityWorkflowOperation.UpdateCreatorProfile,
            IdentityWorkflowOperation.UpdateDisclosurePreferences,
            IdentityWorkflowOperation.RequestAccountDeletion,
            IdentityWorkflowOperation.RequestAccountDataExport,
        };

        Assert.All(unrelated, operation =>
        {
            var decision = IdentityWorkflowCapabilityPolicy.Evaluate(Enabled(), operation, account);
            Assert.False(decision.Allowed);
            Assert.Equal(IdentityWorkflowStopReason.AccountUnavailable, decision.StopReason);
        });
    }

    [Theory]
    [InlineData(UserAccountStatus.Active, true)]
    [InlineData(UserAccountStatus.Suspended, true)]
    [InlineData(UserAccountStatus.DeletionPending, true)]
    [InlineData(UserAccountStatus.Deleted, false)]
    public void LogoutRemainsAvailableForSessionContainment(UserAccountStatus status, bool allowed)
    {
        var account = Account(status);

        Assert.Equal(allowed, IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(), IdentityWorkflowOperation.LogoutCurrentSession, account).Allowed);
        Assert.Equal(allowed, IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(), IdentityWorkflowOperation.LogoutAllSessions, account).Allowed);
    }

    [Fact]
    public void OnlyDeletionPendingAccountMayCancelDeletion()
    {
        Assert.True(IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(),
            IdentityWorkflowOperation.CancelAccountDeletion,
            Account(UserAccountStatus.DeletionPending)).Allowed);
        Assert.False(IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(),
            IdentityWorkflowOperation.CancelAccountDeletion,
            Account(UserAccountStatus.Active)).Allowed);
    }

    [Fact]
    public void PublicProfileReadRequiresIndependentCommunityGate()
    {
        var account = Account(UserAccountStatus.Active);
        var accountsOnly = new IdentityWorkflowCapabilities(1, AccountsEnabled: true, CommunityEnabled: false);

        var publicRead = IdentityWorkflowCapabilityPolicy.Evaluate(
            accountsOnly, IdentityWorkflowOperation.ReadPublicCreatorProfile, account);
        var ownerRead = IdentityWorkflowCapabilityPolicy.Evaluate(
            accountsOnly, IdentityWorkflowOperation.ReadOwnCreatorProfile, account);

        Assert.False(publicRead.Allowed);
        Assert.Equal(IdentityWorkflowStopReason.CommunityDisabled, publicRead.StopReason);
        Assert.True(ownerRead.Allowed);
    }

    [Fact]
    public void PreAccountOperationsNeedAccountsGateButNoKnownAccount()
    {
        var operations = new[]
        {
            IdentityWorkflowOperation.AuthorizationStart,
            IdentityWorkflowOperation.ProviderCallbackCompletion,
            IdentityWorkflowOperation.AuthorizationCodeRedemption,
        };

        Assert.All(operations, operation =>
            Assert.True(IdentityWorkflowCapabilityPolicy.Evaluate(Enabled(), operation, account: null).Allowed));
        Assert.False(IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(), IdentityWorkflowOperation.RefreshSession, account: null).Allowed);
    }

    [Fact]
    public void EveryDenialMapsToTheSameGenericPublicResult()
    {
        var requestId = Guid.NewGuid();
        var disabled = IdentityWorkflowCapabilityPolicy.Evaluate(
            IdentityWorkflowCapabilities.Disabled,
            IdentityWorkflowOperation.RequestAccountDataExport,
            Account(UserAccountStatus.Active));
        var unavailable = IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(),
            IdentityWorkflowOperation.RequestAccountDataExport,
            Account(UserAccountStatus.Deleted));
        var missing = IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(), IdentityWorkflowOperation.RequestAccountDataExport, account: null);

        var results = new[]
        {
            disabled.ToPublicResult(requestId),
            unavailable.ToPublicResult(requestId),
            missing.ToPublicResult(requestId),
        };
        Assert.All(results, result =>
        {
            Assert.Equal(IdentityPublicOutcome.Rejected, result.Outcome);
            Assert.Equal(IdentityPublicErrorCode.RequestRejected, result.ErrorCode);
        });
        Assert.Single(results.Distinct());
    }

    [Fact]
    public void InvalidVersionOperationAndAccountFailClosed()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled() with { Version = 2 },
            IdentityWorkflowOperation.RefreshSession,
            Account(UserAccountStatus.Active)));
        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(), (IdentityWorkflowOperation)999, Account(UserAccountStatus.Active)));
        Assert.Throws<ArgumentException>(() => IdentityWorkflowCapabilityPolicy.Evaluate(
            Enabled(),
            IdentityWorkflowOperation.RefreshSession,
            Account(UserAccountStatus.Active) with { Id = Guid.Empty }));
    }

    private static IdentityWorkflowCapabilities Enabled() =>
        new(1, AccountsEnabled: true, CommunityEnabled: true);

    private static UserAccount Account(UserAccountStatus status) =>
        new(1, Guid.NewGuid(), status, Now.AddDays(-30), Now.AddDays(-1));

    private static bool IsPreAccount(IdentityWorkflowOperation operation) =>
        operation is IdentityWorkflowOperation.AuthorizationStart or
            IdentityWorkflowOperation.ProviderCallbackCompletion or
            IdentityWorkflowOperation.AuthorizationCodeRedemption;
}
