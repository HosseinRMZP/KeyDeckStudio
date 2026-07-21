namespace KeyDeckStudio.Identity;

internal enum AccountDeletionTransitionStatus
{
    Applied = 0,
    AlreadyApplied = 1,
    NotAuthorized = 2,
    AccountUnavailable = 3,
    StaleRevision = 4,
    InvalidStage = 5,
}

internal sealed record AccountDeletionTransitionResult(
    AccountDeletionTransitionStatus Status,
    AccountDeletionWorkflowState? State);

internal static class AccountDeletionWorkflowTransitions
{
    public static AccountDeletionTransitionResult Request(
        UserAccount account,
        AccountDeletionOwnerContext context,
        RequestAccountDeletionCommand command,
        AccountDeletionWorkflowState? existing)
    {
        IdentityContractValidator.Validate(account);
        AccountDeletionContractValidator.Validate(context);
        AccountDeletionContractValidator.Validate(command);
        if (!IsOwner(context, command.UserAccountId) || account.Id != command.UserAccountId)
        {
            return Result(AccountDeletionTransitionStatus.NotAuthorized);
        }

        if (account.Status != UserAccountStatus.Active)
        {
            return Result(AccountDeletionTransitionStatus.AccountUnavailable);
        }

        if (existing is not null)
        {
            AccountDeletionContractValidator.Validate(existing);
            return existing.WorkflowId == command.WorkflowId &&
                existing.UserAccountId == command.UserAccountId &&
                existing.RequestedAt == command.RequestedAt
                ? Result(AccountDeletionTransitionStatus.AlreadyApplied, existing)
                : Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        var state = new AccountDeletionWorkflowState(
            command.Version,
            command.WorkflowId,
            command.UserAccountId,
            AccountDeletionStage.SessionRevocationRequired,
            UserAccountStatus.DeletionPending,
            RevokedSecurityVersion: null,
            RetentionDecision: null,
            Revision: 1,
            command.RequestedAt,
            command.RequestedAt);
        AccountDeletionContractValidator.Validate(state);
        return Result(AccountDeletionTransitionStatus.Applied, state);
    }

    public static AccountDeletionTransitionResult AcknowledgeSessionRevocation(
        AccountDeletionWorkflowState state,
        AccountDeletionSessionRevocationReceipt receipt)
    {
        AccountDeletionContractValidator.Validate(state);
        AccountDeletionContractValidator.Validate(receipt);
        if (!Matches(state, receipt.WorkflowId, receipt.UserAccountId))
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        if (state.Stage == AccountDeletionStage.RetentionDecisionRequired &&
            state.Revision == receipt.ExpectedRevision + 1 &&
            state.RevokedSecurityVersion == receipt.SecurityVersion &&
            state.UpdatedAt == receipt.RevokedAt)
        {
            return Result(AccountDeletionTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != receipt.ExpectedRevision)
        {
            return Result(AccountDeletionTransitionStatus.StaleRevision);
        }

        if (state.Stage != AccountDeletionStage.SessionRevocationRequired || receipt.RevokedAt < state.UpdatedAt)
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDeletionStage.RetentionDecisionRequired,
            RevokedSecurityVersion = receipt.SecurityVersion,
            Revision = checked(state.Revision + 1),
            UpdatedAt = receipt.RevokedAt,
        });
    }

    public static AccountDeletionTransitionResult ApplyRetentionDecision(
        AccountDeletionWorkflowState state,
        AccountDeletionRetentionDecision decision)
    {
        AccountDeletionContractValidator.Validate(state);
        AccountDeletionContractValidator.Validate(decision);
        if (!Matches(state, decision.WorkflowId, decision.UserAccountId))
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        if (state.RetentionDecision == decision && state.Revision == decision.ExpectedRevision + 1)
        {
            return Result(AccountDeletionTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != decision.ExpectedRevision)
        {
            return Result(AccountDeletionTransitionStatus.StaleRevision);
        }

        if (state.Stage != AccountDeletionStage.RetentionDecisionRequired || decision.DecidedAt < state.UpdatedAt)
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = decision.LegalHoldApplies
                ? AccountDeletionStage.RetentionBlocked
                : AccountDeletionStage.CleanupReady,
            RetentionDecision = decision,
            Revision = checked(state.Revision + 1),
            UpdatedAt = decision.DecidedAt,
        });
    }

    public static AccountDeletionTransitionResult Cancel(
        AccountDeletionOwnerContext context,
        AccountDeletionWorkflowState state,
        CancelAccountDeletionCommand command)
    {
        AccountDeletionContractValidator.Validate(context);
        AccountDeletionContractValidator.Validate(state);
        AccountDeletionContractValidator.Validate(command);
        if (!IsOwner(context, command.UserAccountId))
        {
            return Result(AccountDeletionTransitionStatus.NotAuthorized);
        }

        if (!Matches(state, command.WorkflowId, command.UserAccountId))
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        if (state.Stage == AccountDeletionStage.Cancelled &&
            state.Revision == command.ExpectedRevision + 1 &&
            state.UpdatedAt == command.CancelledAt)
        {
            return Result(AccountDeletionTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != command.ExpectedRevision)
        {
            return Result(AccountDeletionTransitionStatus.StaleRevision);
        }

        if (state.Stage is AccountDeletionStage.CleanupReady or AccountDeletionStage.Completed ||
            command.CancelledAt < state.UpdatedAt)
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDeletionStage.Cancelled,
            RequiredAccountStatus = UserAccountStatus.Active,
            Revision = checked(state.Revision + 1),
            UpdatedAt = command.CancelledAt,
        });
    }

    public static AccountDeletionTransitionResult Complete(
        AccountDeletionWorkflowState state,
        CompleteAccountDeletionCommand command)
    {
        AccountDeletionContractValidator.Validate(state);
        AccountDeletionContractValidator.Validate(command);
        if (!Matches(state, command.WorkflowId, command.UserAccountId))
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        if (state.Stage == AccountDeletionStage.Completed &&
            state.Revision == command.ExpectedRevision + 1 &&
            state.UpdatedAt == command.CompletedAt)
        {
            return Result(AccountDeletionTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != command.ExpectedRevision)
        {
            return Result(AccountDeletionTransitionStatus.StaleRevision);
        }

        if (state.Stage != AccountDeletionStage.CleanupReady || command.CompletedAt < state.UpdatedAt)
        {
            return Result(AccountDeletionTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDeletionStage.Completed,
            RequiredAccountStatus = UserAccountStatus.Deleted,
            Revision = checked(state.Revision + 1),
            UpdatedAt = command.CompletedAt,
        });
    }

    private static AccountDeletionTransitionResult Apply(AccountDeletionWorkflowState state)
    {
        AccountDeletionContractValidator.Validate(state);
        return Result(AccountDeletionTransitionStatus.Applied, state);
    }

    private static bool IsOwner(AccountDeletionOwnerContext context, Guid accountId) =>
        context.CallerKind == CreatorProfileViewerKind.Authenticated &&
        context.AuthenticatedAccountId == accountId;

    private static bool Matches(AccountDeletionWorkflowState state, Guid workflowId, Guid accountId) =>
        state.WorkflowId == workflowId && state.UserAccountId == accountId;

    private static AccountDeletionTransitionResult Result(
        AccountDeletionTransitionStatus status,
        AccountDeletionWorkflowState? state = null) =>
        new(status, state);
}
