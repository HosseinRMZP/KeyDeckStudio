using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.Tests;

public sealed class AutomationPlanProviderTests
{
    private static readonly AutomationKeySelection SelectedKey = new(
        "kbd_test",
        ScanCode: 0x4F,
        VirtualKey: 0x61,
        IsExtended: false);

    [Fact]
    public async Task ExistingNotepadParserProducesReadyInertPlan()
    {
        var provider = new DeterministicAutomationPlanProvider();

        var proposal = await provider.CreateProposalAsync(
            new AutomationIntentRequest("نوت پد را باز کن", SelectedKey),
            TestContext.Current.CancellationToken);
        var validation = AutomationPlanValidator.Validate(proposal);

        var step = Assert.Single(proposal.Steps);
        Assert.Equal(AutomationPlanActionType.OpenNotepad, step.ActionType);
        Assert.Equal(AutomationPlanTriggerKind.Press, proposal.DetectedTrigger!.Kind);
        Assert.Equal(AutomationIntentLanguage.Persian, proposal.DetectedLanguage);
        Assert.Equal([AutomationPermissionRequirement.LaunchApplication], proposal.RequiredPermissions);
        Assert.Contains(AutomationPlanWarning.ForegroundKeyNotSuppressed, proposal.Warnings);
        Assert.True(validation.IsValid);
        Assert.True(validation.IsReadyToSave);
    }

    [Fact]
    public async Task AudioProposalUsesOpaqueSelectedReferenceWithoutFilePath()
    {
        var provider = new DeterministicAutomationPlanProvider();

        var proposal = await provider.CreateProposalAsync(
            new AutomationIntentRequest("این صدا را پخش کن", SelectedKey, ["media_01"]),
            TestContext.Current.CancellationToken);

        var step = Assert.Single(proposal.Steps);
        Assert.Equal(AutomationPlanActionType.PlayAudio, step.ActionType);
        Assert.Equal("media_01", step.MediaReferenceId);
        Assert.Null(step.ApplicationReferenceId);
        Assert.DoesNotContain(AutomationMissingInformation.Audio, proposal.MissingInformation);
        Assert.True(AutomationPlanValidator.Validate(proposal).IsReadyToSave);
    }

    [Fact]
    public async Task PickerAndTriggerRequirementsBlockSavingButAllowPreview()
    {
        var provider = new DeterministicAutomationPlanProvider();

        var proposal = await provider.CreateProposalAsync(
            new AutomationIntentRequest("یک برنامه را باز کن"),
            TestContext.Current.CancellationToken);
        var validation = AutomationPlanValidator.Validate(proposal);

        Assert.Contains(AutomationMissingInformation.Application, proposal.MissingInformation);
        Assert.Contains(AutomationMissingInformation.Trigger, proposal.MissingInformation);
        Assert.Contains(AutomationMissingInformation.Device, proposal.MissingInformation);
        Assert.Contains(AutomationMissingInformation.Key, proposal.MissingInformation);
        Assert.True(validation.IsValid);
        Assert.False(validation.IsReadyToSave);
    }

    [Fact]
    public async Task UnsupportedIntentCannotProduceExecutableStep()
    {
        var provider = new DeterministicAutomationPlanProvider();

        var proposal = await provider.CreateProposalAsync(
            new AutomationIntentRequest("نور اتاق را آبی کن", SelectedKey),
            TestContext.Current.CancellationToken);

        Assert.Empty(proposal.Steps);
        Assert.Contains(AutomationMissingInformation.Action, proposal.MissingInformation);
        Assert.True(AutomationPlanValidator.Validate(proposal).IsValid);
        Assert.False(AutomationPlanValidator.Validate(proposal).IsReadyToSave);
    }

    [Fact]
    public async Task CancellationStopsProposalCreationBeforeParsing()
    {
        var provider = new DeterministicAutomationPlanProvider();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CreateProposalAsync(
            new AutomationIntentRequest("Open Notepad", SelectedKey),
            cancellation.Token));
    }

    [Fact]
    public void ValidatorRejectsPermissionMismatchAndForwardDependency()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var proposal = new AutomationPlanProposal(
            Guid.NewGuid(),
            "Open Notepad",
            AutomationIntentLanguage.English,
            new AutomationTriggerProposal(
                AutomationPlanTriggerKind.ManualButton),
            [
                new AutomationPlanStep(
                    firstId,
                    AutomationPlanActionType.OpenNotepad,
                    dependsOn: [secondId]),
                new AutomationPlanStep(secondId, AutomationPlanActionType.OpenNotepad),
            ],
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            [],
            [],
            [],
            1,
            "Open Notepad twice");

        var result = AutomationPlanValidator.Validate(proposal);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == "step_dependency_invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "permissions_do_not_match_steps");
    }

    [Fact]
    public void ValidatorRejectsNullProviderStepWithoutThrowing()
    {
        var proposal = new AutomationPlanProposal(
            Guid.NewGuid(),
            "Open Notepad",
            AutomationIntentLanguage.English,
            new AutomationTriggerProposal(AutomationPlanTriggerKind.ManualButton),
            [null!],
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            [],
            [],
            [],
            0.5m,
            "Open Notepad");

        var validation = AutomationPlanValidator.Validate(proposal);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Issues, issue => issue.Code == "step_identity_invalid");
    }

    [Fact]
    public void RequestSnapshotsMutableMediaReferences()
    {
        var references = new List<string> { "media_01" };

        var request = new AutomationIntentRequest("play audio", SelectedKey, references);
        references[0] = "changed";

        Assert.Equal("media_01", Assert.Single(request.SelectedMediaReferenceIds));
    }
}
