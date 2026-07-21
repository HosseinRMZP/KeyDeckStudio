namespace KeyDeckStudio.Identity;

/// <summary>Identity and Creator Profile operations covered by the cross-workflow capability policy.</summary>
public enum IdentityWorkflowOperation
{
    /// <summary>Starts browser authorization before an account is known.</summary>
    AuthorizationStart = 0,
    /// <summary>Completes an already verified provider callback.</summary>
    ProviderCallbackCompletion = 1,
    /// <summary>Redeems a one-time authorization code.</summary>
    AuthorizationCodeRedemption = 2,
    /// <summary>Refreshes an authenticated session.</summary>
    RefreshSession = 3,
    /// <summary>Revokes the current session.</summary>
    LogoutCurrentSession = 4,
    /// <summary>Revokes every account session.</summary>
    LogoutAllSessions = 5,
    /// <summary>Links an external identity.</summary>
    LinkExternalIdentity = 6,
    /// <summary>Unlinks an external identity.</summary>
    UnlinkExternalIdentity = 7,
    /// <summary>Reads the owner's Creator Profile.</summary>
    ReadOwnCreatorProfile = 8,
    /// <summary>Reads a public Creator Profile.</summary>
    ReadPublicCreatorProfile = 9,
    /// <summary>Updates the owner's Creator Profile.</summary>
    UpdateCreatorProfile = 10,
    /// <summary>Updates optional-field disclosure preferences.</summary>
    UpdateDisclosurePreferences = 11,
    /// <summary>Starts account deletion.</summary>
    RequestAccountDeletion = 12,
    /// <summary>Cancels an account deletion that has not crossed its cleanup boundary.</summary>
    CancelAccountDeletion = 13,
    /// <summary>Starts an account-data export.</summary>
    RequestAccountDataExport = 14,
    /// <summary>Cancels an account-data export.</summary>
    CancelAccountDataExport = 15,
}

/// <summary>Fail-closed feature gates for cross-workflow Identity authorization.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="AccountsEnabled">Whether any account workflow may be considered.</param>
/// <param name="CommunityEnabled">Whether public Community reads may be considered.</param>
public sealed record IdentityWorkflowCapabilities(
    int Version,
    bool AccountsEnabled,
    bool CommunityEnabled)
{
    /// <summary>Gets the default with every future workflow disabled.</summary>
    public static IdentityWorkflowCapabilities Disabled { get; } =
        new(IdentityContractValidator.CurrentVersion, AccountsEnabled: false, CommunityEnabled: false);
}

internal enum IdentityWorkflowStopReason
{
    None = 0,
    AccountsDisabled = 1,
    CommunityDisabled = 2,
    AccountRequired = 3,
    AccountUnavailable = 4,
}

internal sealed record IdentityWorkflowCapabilityDecision(
    bool Allowed,
    IdentityWorkflowStopReason StopReason)
{
    public IdentityPublicResult ToPublicResult(Guid requestId)
    {
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException("Request ID cannot be empty.", nameof(requestId));
        }

        return Allowed
            ? new(
                IdentityContractValidator.CurrentVersion,
                requestId,
                IdentityPublicOutcome.Accepted,
                ErrorCode: null)
            : new(
                IdentityContractValidator.CurrentVersion,
                requestId,
                IdentityPublicOutcome.Rejected,
                IdentityPublicErrorCode.RequestRejected);
    }

    public override string ToString() =>
        $"{nameof(IdentityWorkflowCapabilityDecision)} {{ Allowed = {Allowed}, StopReason = {StopReason} }}";
}

internal static class IdentityWorkflowCapabilityPolicy
{
    public static IdentityWorkflowCapabilityDecision Evaluate(
        IdentityWorkflowCapabilities capabilities,
        IdentityWorkflowOperation operation,
        UserAccount? account)
    {
        Validate(capabilities, operation);
        if (!capabilities.AccountsEnabled)
        {
            return Deny(IdentityWorkflowStopReason.AccountsDisabled);
        }

        if (operation == IdentityWorkflowOperation.ReadPublicCreatorProfile && !capabilities.CommunityEnabled)
        {
            return Deny(IdentityWorkflowStopReason.CommunityDisabled);
        }

        if (IsPreAccountOperation(operation))
        {
            if (account is not null)
            {
                IdentityContractValidator.Validate(account);
            }

            return Allow();
        }

        if (account is null)
        {
            return Deny(IdentityWorkflowStopReason.AccountRequired);
        }

        IdentityContractValidator.Validate(account);
        if (operation is IdentityWorkflowOperation.LogoutCurrentSession or IdentityWorkflowOperation.LogoutAllSessions)
        {
            return account.Status is UserAccountStatus.Active or
                UserAccountStatus.Suspended or
                UserAccountStatus.DeletionPending
                ? Allow()
                : Deny(IdentityWorkflowStopReason.AccountUnavailable);
        }

        if (operation == IdentityWorkflowOperation.CancelAccountDeletion)
        {
            return account.Status == UserAccountStatus.DeletionPending
                ? Allow()
                : Deny(IdentityWorkflowStopReason.AccountUnavailable);
        }

        return account.Status == UserAccountStatus.Active
            ? Allow()
            : Deny(IdentityWorkflowStopReason.AccountUnavailable);
    }

    private static bool IsPreAccountOperation(IdentityWorkflowOperation operation) =>
        operation is IdentityWorkflowOperation.AuthorizationStart or
            IdentityWorkflowOperation.ProviderCallbackCompletion or
            IdentityWorkflowOperation.AuthorizationCodeRedemption;

    private static IdentityWorkflowCapabilityDecision Allow() =>
        new(Allowed: true, IdentityWorkflowStopReason.None);

    private static IdentityWorkflowCapabilityDecision Deny(IdentityWorkflowStopReason reason) =>
        new(Allowed: false, reason);

    private static void Validate(
        IdentityWorkflowCapabilities capabilities,
        IdentityWorkflowOperation operation)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        if (capabilities.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capabilities), capabilities.Version, "Unsupported Identity workflow capability version.");
        }

        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported Identity workflow operation.");
        }
    }
}
