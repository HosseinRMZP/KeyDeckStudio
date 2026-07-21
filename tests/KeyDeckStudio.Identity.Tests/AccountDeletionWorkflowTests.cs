namespace KeyDeckStudio.Identity.Tests;

public sealed class AccountDeletionWorkflowTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void OwnerRequestRequiresSessionRevocationBeforeAnyCleanupDecision()
    {
        var account = Account();

        var result = AccountDeletionWorkflowTransitions.Request(
            account, Owner(account.Id), Request(account.Id), existing: null);

        Assert.Equal(AccountDeletionTransitionStatus.Applied, result.Status);
        Assert.Equal(AccountDeletionStage.SessionRevocationRequired, result.State!.Stage);
        Assert.Equal(UserAccountStatus.DeletionPending, result.State.RequiredAccountStatus);
        Assert.Null(result.State.RevokedSecurityVersion);
        Assert.Null(result.State.RetentionDecision);
    }

    [Fact]
    public void AnonymousAndNonOwnerRequestsFailWithoutStateOrAccountOracle()
    {
        var account = Account();
        var anonymous = new AccountDeletionOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);

        var anonymousResult = AccountDeletionWorkflowTransitions.Request(
            account, anonymous, Request(account.Id), null);
        var otherResult = AccountDeletionWorkflowTransitions.Request(
            account, Owner(Guid.NewGuid()), Request(account.Id), null);

        Assert.Equal(AccountDeletionTransitionStatus.NotAuthorized, anonymousResult.Status);
        Assert.Equal(AccountDeletionTransitionStatus.NotAuthorized, otherResult.Status);
        Assert.Null(anonymousResult.State);
        Assert.Null(otherResult.State);
    }

    [Fact]
    public void ExactRequestAndProgressReplayAreIdempotent()
    {
        var account = Account();
        var command = Request(account.Id);
        var started = AccountDeletionWorkflowTransitions.Request(account, Owner(account.Id), command, null).State!;
        var replay = AccountDeletionWorkflowTransitions.Request(account, Owner(account.Id), command, started);
        var receipt = Receipt(started);
        var acknowledged = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(started, receipt);
        var acknowledgementReplay = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(
            acknowledged.State!, receipt);

        Assert.Equal(AccountDeletionTransitionStatus.AlreadyApplied, replay.Status);
        Assert.Equal(AccountDeletionTransitionStatus.AlreadyApplied, acknowledgementReplay.Status);
        Assert.Equal(acknowledged.State, acknowledgementReplay.State);
    }

    [Fact]
    public void SessionRevocationAndExplicitRetentionDecisionReachCleanupBoundary()
    {
        var state = Start();
        state = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(state, Receipt(state)).State!;
        var decision = Decision(state, legalHold: false);

        var result = AccountDeletionWorkflowTransitions.ApplyRetentionDecision(state, decision);

        Assert.Equal(AccountDeletionStage.CleanupReady, result.State!.Stage);
        Assert.Equal(AccountDeletionPublicContentDisposition.Anonymize,
            result.State.RetentionDecision!.PublicContentDisposition);
        Assert.True(result.State.RetentionDecision.RetainModerationEvidence);
    }

    [Fact]
    public void LegalHoldBlocksCompletionAndRemainsExplicit()
    {
        var state = Start();
        state = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(state, Receipt(state)).State!;
        state = AccountDeletionWorkflowTransitions.ApplyRetentionDecision(
            state, Decision(state, legalHold: true)).State!;

        var completion = AccountDeletionWorkflowTransitions.Complete(
            state,
            new(1, state.WorkflowId, state.UserAccountId, state.Revision, Now.AddMinutes(3)));

        Assert.Equal(AccountDeletionStage.RetentionBlocked, state.Stage);
        Assert.True(state.RetentionDecision!.LegalHoldApplies);
        Assert.Equal(AccountDeletionTransitionStatus.InvalidStage, completion.Status);
        Assert.Null(completion.State);
    }

    [Fact]
    public void CancellationIsAllowedBeforeButNotAfterCleanupBoundary()
    {
        var early = Start();
        var earlyResult = AccountDeletionWorkflowTransitions.Cancel(
            Owner(early.UserAccountId), early, Cancel(early, Now.AddMinutes(1)));
        var ready = Start();
        ready = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(ready, Receipt(ready)).State!;
        ready = AccountDeletionWorkflowTransitions.ApplyRetentionDecision(
            ready, Decision(ready, legalHold: false)).State!;
        var lateResult = AccountDeletionWorkflowTransitions.Cancel(
            Owner(ready.UserAccountId), ready, Cancel(ready, Now.AddMinutes(3)));

        Assert.Equal(AccountDeletionStage.Cancelled, earlyResult.State!.Stage);
        Assert.Equal(UserAccountStatus.Active, earlyResult.State.RequiredAccountStatus);
        Assert.Equal(AccountDeletionTransitionStatus.InvalidStage, lateResult.Status);
    }

    [Fact]
    public void StaleRevisionAndMismatchedWorkflowNeverMutate()
    {
        var state = Start();
        var stale = Receipt(state) with { ExpectedRevision = state.Revision + 1 };
        var mismatch = Receipt(state) with { WorkflowId = Guid.NewGuid() };

        var staleResult = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(state, stale);
        var mismatchResult = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(state, mismatch);

        Assert.Equal(AccountDeletionTransitionStatus.StaleRevision, staleResult.Status);
        Assert.Equal(AccountDeletionTransitionStatus.InvalidStage, mismatchResult.Status);
        Assert.Null(staleResult.State);
        Assert.Null(mismatchResult.State);
    }

    [Fact]
    public void CompletionIsTerminalAndRequiresRecordedClearRetentionDecision()
    {
        var state = Start();
        state = AccountDeletionWorkflowTransitions.AcknowledgeSessionRevocation(state, Receipt(state)).State!;
        state = AccountDeletionWorkflowTransitions.ApplyRetentionDecision(
            state, Decision(state, legalHold: false)).State!;
        var command = new CompleteAccountDeletionCommand(
            1, state.WorkflowId, state.UserAccountId, state.Revision, Now.AddMinutes(3));
        var completed = AccountDeletionWorkflowTransitions.Complete(state, command);
        var replay = AccountDeletionWorkflowTransitions.Complete(completed.State!, command);

        Assert.Equal(AccountDeletionStage.Completed, completed.State!.Stage);
        Assert.Equal(UserAccountStatus.Deleted, completed.State.RequiredAccountStatus);
        Assert.Equal(AccountDeletionTransitionStatus.AlreadyApplied, replay.Status);
    }

    [Fact]
    public void ValidationAndDiagnosticsFailClosedAndRedactIdentity()
    {
        var account = Account();
        var context = Owner(account.Id);
        var state = Start(account);

        Assert.Throws<ArgumentException>(() => AccountDeletionContractValidator.Validate(
            new AccountDeletionOwnerContext(1, CreatorProfileViewerKind.Anonymous, account.Id)));
        Assert.Throws<ArgumentException>(() => AccountDeletionContractValidator.Validate(
            Request(account.Id) with { AuthenticatedAt = Now.AddMinutes(-11) }));
        Assert.Throws<ArgumentException>(() => AccountDeletionContractValidator.Validate(
            state with { Stage = AccountDeletionStage.CleanupReady }));
        Assert.DoesNotContain(account.Id.ToString(), context.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(account.Id.ToString(), state.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(state.WorkflowId.ToString(), state.ToString(), StringComparison.Ordinal);
    }

    private static UserAccount Account() =>
        new(1, Guid.NewGuid(), UserAccountStatus.Active, Now.AddDays(-30), Now.AddDays(-1));

    private static AccountDeletionOwnerContext Owner(Guid accountId) =>
        new(1, CreatorProfileViewerKind.Authenticated, accountId);

    private static RequestAccountDeletionCommand Request(Guid accountId) =>
        new(1, Guid.NewGuid(), accountId, Now.AddMinutes(-1), Now);

    private static AccountDeletionWorkflowState Start(UserAccount? account = null)
    {
        account ??= Account();
        return AccountDeletionWorkflowTransitions.Request(
            account, Owner(account.Id), Request(account.Id), null).State!;
    }

    private static AccountDeletionSessionRevocationReceipt Receipt(AccountDeletionWorkflowState state) =>
        new(1, state.WorkflowId, state.UserAccountId, state.Revision, SecurityVersion: 8, Now.AddMinutes(1));

    private static AccountDeletionRetentionDecision Decision(
        AccountDeletionWorkflowState state,
        bool legalHold) =>
        new(
            1,
            state.WorkflowId,
            state.UserAccountId,
            state.Revision,
            legalHold,
            AccountDeletionPublicContentDisposition.Anonymize,
            RetainModerationEvidence: true,
            Now.AddMinutes(2));

    private static CancelAccountDeletionCommand Cancel(
        AccountDeletionWorkflowState state,
        DateTimeOffset cancelledAt) =>
        new(
            1,
            state.WorkflowId,
            state.UserAccountId,
            state.Revision,
            cancelledAt.AddMinutes(-1),
            cancelledAt);
}
