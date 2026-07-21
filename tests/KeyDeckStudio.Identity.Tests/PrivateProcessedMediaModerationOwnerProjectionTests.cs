using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Theory]
    [InlineData(
        MediaModerationStatus.Approved,
        PrivateProcessedMediaModerationReasonCode.PolicyCompliant,
        PrivateProcessedMediaModerationOwnerNextAction.ApprovedNoAutomaticAction)]
    [InlineData(
        MediaModerationStatus.Rejected,
        PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense,
        PrivateProcessedMediaModerationOwnerNextAction.UpdateSourceOrLicenseAndResubmit)]
    [InlineData(
        MediaModerationStatus.Rejected,
        PrivateProcessedMediaModerationReasonCode.MalwareOrUnsafe,
        PrivateProcessedMediaModerationOwnerNextAction.ReplaceMediaAndResubmit)]
    [InlineData(
        MediaModerationStatus.Rejected,
        PrivateProcessedMediaModerationReasonCode.PrivacyOrImpersonation,
        PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit)]
    [InlineData(
        MediaModerationStatus.Rejected,
        PrivateProcessedMediaModerationReasonCode.HarassmentOrHate,
        PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit)]
    [InlineData(
        MediaModerationStatus.Rejected,
        PrivateProcessedMediaModerationReasonCode.SpamOrDeception,
        PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit)]
    [InlineData(
        MediaModerationStatus.Rejected,
        PrivateProcessedMediaModerationReasonCode.UnsupportedContent,
        PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit)]
    public void ExactOwnerReceivesOnlySafeActionableProjection(
        MediaModerationStatus outcome,
        PrivateProcessedMediaModerationReasonCode reason,
        PrivateProcessedMediaModerationOwnerNextAction expectedAction)
    {
        var state = DecidedOwnerProjectionState(out _, outcome, reason);
        var draft = state.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, Owner(draft));

        var projection = PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(read, state);

        Assert.True(read.Allowed);
        Assert.Equal(expectedAction, projection.NextAction);
        Assert.Equal(outcome, projection.Outcome);
        Assert.Equal(reason, projection.ReasonCode);
        Assert.Equal(ContentVisibility.Private, draft.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, draft.ModerationStatus);
    }

    [Fact]
    public void AnonymousAndNonOwnerReadsFailClosed()
    {
        var state = DecidedOwnerProjectionState(out _);
        var anonymous = new PrivateProcessedMediaMetadataOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var other = new PrivateProcessedMediaMetadataOwnerContext(
            1, CreatorProfileViewerKind.Authenticated, Guid.NewGuid());

        var anonymousRead = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, anonymous);
        var otherRead = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, other);

        Assert.False(anonymousRead.Allowed);
        Assert.Equal(PrivateProcessedMediaModerationOwnerReadStopReason.NotOwner, anonymousRead.StopReason);
        Assert.False(otherRead.Allowed);
        Assert.Equal(PrivateProcessedMediaModerationOwnerReadStopReason.NotOwner, otherRead.StopReason);
    }

    [Fact]
    public void MissingDecisionCannotBeProjected()
    {
        var state = SubmittedDecisionState();
        var draft = state.IntakeState.MetadataState.DraftState.Draft!;

        var read = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, Owner(draft));

        Assert.False(read.Allowed);
        Assert.Equal(PrivateProcessedMediaModerationOwnerReadStopReason.DecisionMissing, read.StopReason);
        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(read, state));
    }

    [Fact]
    public void StaleOrMismatchedAuthorizationCannotProject()
    {
        var state = DecidedOwnerProjectionState(out _);
        var draft = state.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, Owner(draft));

        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(
                read with { DecisionId = Guid.NewGuid() }, state));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(
                read with { DraftRevision = read.DraftRevision + 1 }, state));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(
                read with { Outcome = MediaModerationStatus.Rejected }, state));
    }

    [Fact]
    public void ProjectionExcludesInternalAndDeliveryFacts()
    {
        var propertyNames = typeof(PrivateProcessedMediaModerationOwnerProjection)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[]
        {
            "Reviewer", "Authorization", "DecisionId", "Request", "Intake", "Output", "Metadata",
            "Url", "Path", "Credential", "Visibility", "Published", "Delivery",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void InvalidProjectionCombinationIsRejected()
    {
        var state = DecidedOwnerProjectionState(out _);
        var draft = state.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, Owner(draft));
        var projection = PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(read, state);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationOwnerProjectionContractValidator.Validate(
                projection with
                {
                    NextAction = PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit,
                }));
    }

    [Fact]
    public void ReadAndProjectionDiagnosticsRedactAssetAndDecisionIds()
    {
        var state = DecidedOwnerProjectionState(out _);
        var draft = state.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationOwnerProjectionPolicy.Evaluate(state, Owner(draft));
        var projection = PrivateProcessedMediaModerationOwnerProjectionPolicy.CreateProjection(read, state);

        Assert.DoesNotContain(read.DecisionId!.Value.ToString(), read.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(projection.AssetId.ToString(), projection.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaModerationDecisionState DecidedOwnerProjectionState(
        out PrivateProcessedMediaReviewerContext reviewer,
        MediaModerationStatus outcome = MediaModerationStatus.Approved,
        PrivateProcessedMediaModerationReasonCode reason =
            PrivateProcessedMediaModerationReasonCode.PolicyCompliant)
    {
        var state = SubmittedDecisionState();
        reviewer = TrustedReviewer();
        var decided = PrivateProcessedMediaModerationDecisionTransition.Decide(
            state, reviewer, Decision(state, reviewer, outcome, reason));
        return decided.State!;
    }
}
