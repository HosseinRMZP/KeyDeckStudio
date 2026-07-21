namespace KeyDeckStudio.Identity;

internal enum AccountDataExportTransitionStatus
{
    Applied = 0,
    AlreadyApplied = 1,
    NotAuthorized = 2,
    AccountUnavailable = 3,
    StaleRevision = 4,
    InvalidStage = 5,
}

internal sealed record AccountDataExportTransitionResult(
    AccountDataExportTransitionStatus Status,
    AccountDataExportWorkflowState? State);

internal static class AccountDataExportTransitions
{
    public static AccountDataExportTransitionResult Request(
        UserAccount account,
        AccountDataExportOwnerContext context,
        RequestAccountDataExportCommand command,
        AccountDataExportWorkflowState? existing)
    {
        IdentityContractValidator.Validate(account);
        AccountDataExportContractValidator.Validate(context);
        AccountDataExportContractValidator.Validate(command);
        if (!IsOwner(context, command.UserAccountId) || account.Id != command.UserAccountId)
        {
            return Result(AccountDataExportTransitionStatus.NotAuthorized);
        }

        if (account.Status != UserAccountStatus.Active)
        {
            return Result(AccountDataExportTransitionStatus.AccountUnavailable);
        }

        if (existing is not null)
        {
            AccountDataExportContractValidator.Validate(existing);
            return existing.WorkflowId == command.WorkflowId &&
                existing.UserAccountId == command.UserAccountId &&
                existing.RequestedAt == command.RequestedAt &&
                existing.ExpiresAt == command.ExpiresAt
                ? Result(AccountDataExportTransitionStatus.AlreadyApplied, existing)
                : Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        var state = new AccountDataExportWorkflowState(
            command.Version,
            command.WorkflowId,
            command.UserAccountId,
            AccountDataExportStage.Requested,
            Manifest: null,
            Revision: 1,
            command.RequestedAt,
            command.RequestedAt,
            command.ExpiresAt);
        return Apply(state);
    }

    public static AccountDataExportTransitionResult RecordManifest(
        AccountDataExportWorkflowState state,
        AccountDataExportManifest manifest)
    {
        AccountDataExportContractValidator.Validate(state);
        var safeManifest = AccountDataExportContractValidator.Snapshot(manifest);
        if (!Matches(state, safeManifest.WorkflowId, safeManifest.UserAccountId))
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        if (state.Stage == AccountDataExportStage.ManifestRecorded &&
            state.Revision == safeManifest.ExpectedRevision + 1 &&
            state.Manifest is not null &&
            ManifestsEqual(state.Manifest, safeManifest))
        {
            return Result(AccountDataExportTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != safeManifest.ExpectedRevision)
        {
            return Result(AccountDataExportTransitionStatus.StaleRevision);
        }

        if (state.Stage != AccountDataExportStage.Requested ||
            safeManifest.CreatedAt < state.UpdatedAt ||
            safeManifest.CreatedAt >= state.ExpiresAt)
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDataExportStage.ManifestRecorded,
            Manifest = safeManifest,
            Revision = checked(state.Revision + 1),
            UpdatedAt = safeManifest.CreatedAt,
        });
    }

    public static AccountDataExportTransitionResult Cancel(
        AccountDataExportOwnerContext context,
        AccountDataExportWorkflowState state,
        CancelAccountDataExportCommand command)
    {
        AccountDataExportContractValidator.Validate(context);
        AccountDataExportContractValidator.Validate(state);
        AccountDataExportContractValidator.Validate(command);
        if (!IsOwner(context, command.UserAccountId))
        {
            return Result(AccountDataExportTransitionStatus.NotAuthorized);
        }

        if (!Matches(state, command.WorkflowId, command.UserAccountId))
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        if (state.Stage == AccountDataExportStage.Cancelled &&
            state.Revision == command.ExpectedRevision + 1 &&
            state.UpdatedAt == command.CancelledAt)
        {
            return Result(AccountDataExportTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != command.ExpectedRevision)
        {
            return Result(AccountDataExportTransitionStatus.StaleRevision);
        }

        if (state.Stage is AccountDataExportStage.Completed or AccountDataExportStage.Expired ||
            command.CancelledAt < state.UpdatedAt || command.CancelledAt >= state.ExpiresAt)
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDataExportStage.Cancelled,
            Revision = checked(state.Revision + 1),
            UpdatedAt = command.CancelledAt,
        });
    }

    public static AccountDataExportTransitionResult Complete(
        AccountDataExportWorkflowState state,
        CompleteAccountDataExportCommand command)
    {
        AccountDataExportContractValidator.Validate(state);
        AccountDataExportContractValidator.Validate(command);
        if (!Matches(state, command.WorkflowId, command.UserAccountId))
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        if (state.Stage == AccountDataExportStage.Completed &&
            state.Revision == command.ExpectedRevision + 1 &&
            state.UpdatedAt == command.CompletedAt)
        {
            return Result(AccountDataExportTransitionStatus.AlreadyApplied, state);
        }

        if (state.Revision != command.ExpectedRevision)
        {
            return Result(AccountDataExportTransitionStatus.StaleRevision);
        }

        if (state.Stage != AccountDataExportStage.ManifestRecorded ||
            command.CompletedAt < state.UpdatedAt || command.CompletedAt >= state.ExpiresAt)
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDataExportStage.Completed,
            Revision = checked(state.Revision + 1),
            UpdatedAt = command.CompletedAt,
        });
    }

    public static AccountDataExportTransitionResult Expire(
        AccountDataExportWorkflowState state,
        DateTimeOffset observedAt)
    {
        AccountDataExportContractValidator.Validate(state);
        if (observedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Observed time must be UTC.", nameof(observedAt));
        }

        if (state.Stage == AccountDataExportStage.Expired)
        {
            return Result(AccountDataExportTransitionStatus.AlreadyApplied, state);
        }

        if (state.Stage is AccountDataExportStage.Completed or AccountDataExportStage.Cancelled ||
            observedAt < state.ExpiresAt)
        {
            return Result(AccountDataExportTransitionStatus.InvalidStage);
        }

        return Apply(state with
        {
            Stage = AccountDataExportStage.Expired,
            Revision = checked(state.Revision + 1),
            UpdatedAt = observedAt,
        });
    }

    private static AccountDataExportTransitionResult Apply(AccountDataExportWorkflowState state)
    {
        AccountDataExportContractValidator.Validate(state);
        return Result(AccountDataExportTransitionStatus.Applied, state);
    }

    private static bool IsOwner(AccountDataExportOwnerContext context, Guid accountId) =>
        context.CallerKind == CreatorProfileViewerKind.Authenticated &&
        context.AuthenticatedAccountId == accountId;

    private static bool Matches(AccountDataExportWorkflowState state, Guid workflowId, Guid accountId) =>
        state.WorkflowId == workflowId && state.UserAccountId == accountId;

    private static bool ManifestsEqual(
        AccountDataExportManifest first,
        AccountDataExportManifest second) =>
        first.Version == second.Version &&
        first.WorkflowId == second.WorkflowId &&
        first.UserAccountId == second.UserAccountId &&
        first.ExpectedRevision == second.ExpectedRevision &&
        first.CreatedAt == second.CreatedAt &&
        first.IncludedCategories.SequenceEqual(second.IncludedCategories) &&
        first.ExcludedCategories.SequenceEqual(second.ExcludedCategories);

    private static AccountDataExportTransitionResult Result(
        AccountDataExportTransitionStatus status,
        AccountDataExportWorkflowState? state = null) =>
        new(status, state);
}
