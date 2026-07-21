namespace KeyDeckStudio.Identity.Tests;

public sealed class AccountDataExportTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 19, 0, 0, TimeSpan.Zero);

    [Fact]
    public void OwnerRequestCreatesBoundedExpiringWorkflow()
    {
        var account = Account();
        var result = AccountDataExportTransitions.Request(
            account, Owner(account.Id), Request(account.Id), existing: null);

        Assert.Equal(AccountDataExportTransitionStatus.Applied, result.Status);
        Assert.Equal(AccountDataExportStage.Requested, result.State!.Stage);
        Assert.Equal(1, result.State.Revision);
        Assert.Equal(Now.AddHours(1), result.State.ExpiresAt);
        Assert.Null(result.State.Manifest);
    }

    [Fact]
    public void AnonymousAndNonOwnerRequestsFailWithoutState()
    {
        var account = Account();
        var anonymous = new AccountDataExportOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);

        var anonymousResult = AccountDataExportTransitions.Request(
            account, anonymous, Request(account.Id), null);
        var otherResult = AccountDataExportTransitions.Request(
            account, Owner(Guid.NewGuid()), Request(account.Id), null);

        Assert.Equal(AccountDataExportTransitionStatus.NotAuthorized, anonymousResult.Status);
        Assert.Equal(AccountDataExportTransitionStatus.NotAuthorized, otherResult.Status);
        Assert.Null(anonymousResult.State);
        Assert.Null(otherResult.State);
    }

    [Fact]
    public void ExactRequestManifestAndCompletionReplayAreIdempotent()
    {
        var account = Account();
        var request = Request(account.Id);
        var started = AccountDataExportTransitions.Request(account, Owner(account.Id), request, null).State!;
        var requestReplay = AccountDataExportTransitions.Request(account, Owner(account.Id), request, started);
        var manifest = Manifest(started);
        var recorded = AccountDataExportTransitions.RecordManifest(started, manifest);
        var manifestReplay = AccountDataExportTransitions.RecordManifest(recorded.State!, manifest);
        var complete = new CompleteAccountDataExportCommand(
            1, started.WorkflowId, account.Id, recorded.State!.Revision, Now.AddMinutes(2));
        var completed = AccountDataExportTransitions.Complete(recorded.State, complete);
        var completionReplay = AccountDataExportTransitions.Complete(completed.State!, complete);

        Assert.Equal(AccountDataExportTransitionStatus.AlreadyApplied, requestReplay.Status);
        Assert.Equal(AccountDataExportTransitionStatus.AlreadyApplied, manifestReplay.Status);
        Assert.Equal(AccountDataExportTransitionStatus.AlreadyApplied, completionReplay.Status);
    }

    [Fact]
    public void ManifestRequiresEveryProhibitedCategoryAndSnapshotsInputs()
    {
        var state = Start();
        var included = new List<AccountDataExportCategory>
        {
            AccountDataExportCategory.AccountMetadata,
            AccountDataExportCategory.CreatorProfile,
        };
        var excluded = Enum.GetValues<AccountDataExportExcludedCategory>().ToList();
        var manifest = Manifest(state) with
        {
            IncludedCategories = included,
            ExcludedCategories = excluded,
        };

        var result = AccountDataExportTransitions.RecordManifest(state, manifest);
        included.Clear();
        excluded.Clear();

        Assert.Equal(2, result.State!.Manifest!.IncludedCategories.Count);
        Assert.Equal(Enum.GetValues<AccountDataExportExcludedCategory>().Length,
            result.State.Manifest.ExcludedCategories.Count);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<AccountDataExportCategory>)result.State.Manifest.IncludedCategories).Add(
                AccountDataExportCategory.Collections));
    }

    [Fact]
    public void MissingExclusionDuplicateOrUnknownCategoryFailsClosed()
    {
        var state = Start();
        var manifest = Manifest(state);

        Assert.Throws<ArgumentException>(() => AccountDataExportContractValidator.Validate(
            manifest with { ExcludedCategories = manifest.ExcludedCategories.Skip(1).ToArray() }));
        Assert.Throws<ArgumentException>(() => AccountDataExportContractValidator.Validate(
            manifest with
            {
                IncludedCategories = new[]
                {
                    AccountDataExportCategory.AccountMetadata,
                    AccountDataExportCategory.AccountMetadata,
                },
            }));
        Assert.Throws<ArgumentException>(() => AccountDataExportContractValidator.Validate(
            manifest with { IncludedCategories = new[] { (AccountDataExportCategory)999 } }));
    }

    [Fact]
    public void OwnerCanCancelBeforeCompletionButNotAfter()
    {
        var early = Start();
        var cancellation = Cancel(early, Now.AddMinutes(1));
        var cancelled = AccountDataExportTransitions.Cancel(Owner(early.UserAccountId), early, cancellation);
        var ready = Start();
        ready = AccountDataExportTransitions.RecordManifest(ready, Manifest(ready)).State!;
        ready = AccountDataExportTransitions.Complete(
            ready,
            new(1, ready.WorkflowId, ready.UserAccountId, ready.Revision, Now.AddMinutes(2))).State!;
        var late = AccountDataExportTransitions.Cancel(
            Owner(ready.UserAccountId), ready, Cancel(ready, Now.AddMinutes(3)));

        Assert.Equal(AccountDataExportStage.Cancelled, cancelled.State!.Stage);
        Assert.Equal(AccountDataExportTransitionStatus.InvalidStage, late.Status);
    }

    [Fact]
    public void ExpiryIsDeterministicAndPreventsLateManifestOrCompletion()
    {
        var state = Start();
        var tooEarly = AccountDataExportTransitions.Expire(state, state.ExpiresAt.AddTicks(-1));
        var expired = AccountDataExportTransitions.Expire(state, state.ExpiresAt);
        var replay = AccountDataExportTransitions.Expire(expired.State!, state.ExpiresAt.AddMinutes(1));

        Assert.Equal(AccountDataExportTransitionStatus.InvalidStage, tooEarly.Status);
        Assert.Equal(AccountDataExportStage.Expired, expired.State!.Stage);
        Assert.Equal(AccountDataExportTransitionStatus.AlreadyApplied, replay.Status);
        Assert.Equal(AccountDataExportTransitionStatus.InvalidStage,
            AccountDataExportTransitions.RecordManifest(expired.State, Manifest(expired.State)).Status);
    }

    [Fact]
    public void StaleAndMismatchedTransitionsDoNotReturnState()
    {
        var state = Start();
        var stale = Manifest(state) with { ExpectedRevision = state.Revision + 1 };
        var mismatch = Manifest(state) with { WorkflowId = Guid.NewGuid() };

        var staleResult = AccountDataExportTransitions.RecordManifest(state, stale);
        var mismatchResult = AccountDataExportTransitions.RecordManifest(state, mismatch);

        Assert.Equal(AccountDataExportTransitionStatus.StaleRevision, staleResult.Status);
        Assert.Equal(AccountDataExportTransitionStatus.InvalidStage, mismatchResult.Status);
        Assert.Null(staleResult.State);
        Assert.Null(mismatchResult.State);
    }

    [Fact]
    public void ContractsContainNoArtifactLocationAndDiagnosticsRedactIdentity()
    {
        var state = Start();
        var manifest = Manifest(state);
        var propertyNames = new[] { typeof(AccountDataExportWorkflowState), typeof(AccountDataExportManifest) }
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(propertyNames, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Token", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Secret", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(state.UserAccountId.ToString(), state.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(state.WorkflowId.ToString(), state.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(state.UserAccountId.ToString(), manifest.ToString(), StringComparison.Ordinal);
    }

    private static UserAccount Account() =>
        new(1, Guid.NewGuid(), UserAccountStatus.Active, Now.AddDays(-30), Now.AddDays(-1));

    private static AccountDataExportOwnerContext Owner(Guid accountId) =>
        new(1, CreatorProfileViewerKind.Authenticated, accountId);

    private static RequestAccountDataExportCommand Request(Guid accountId) =>
        new(1, Guid.NewGuid(), accountId, Now.AddMinutes(-1), Now, Now.AddHours(1));

    private static AccountDataExportWorkflowState Start()
    {
        var account = Account();
        return AccountDataExportTransitions.Request(account, Owner(account.Id), Request(account.Id), null).State!;
    }

    private static AccountDataExportManifest Manifest(AccountDataExportWorkflowState state) =>
        new(
            1,
            state.WorkflowId,
            state.UserAccountId,
            state.Revision,
            new[]
            {
                AccountDataExportCategory.AccountMetadata,
                AccountDataExportCategory.CreatorProfile,
            },
            Enum.GetValues<AccountDataExportExcludedCategory>(),
            Now.AddMinutes(1));

    private static CancelAccountDataExportCommand Cancel(
        AccountDataExportWorkflowState state,
        DateTimeOffset cancelledAt) =>
        new(
            1,
            state.WorkflowId,
            state.UserAccountId,
            state.Revision,
            cancelledAt.AddMinutes(-1),
            cancelledAt);
}
