using System.IO;
using KeyDeckStudio.Agent.Automation;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.AutomationPlans;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Agent.Tests.Automation;

public sealed class LocalAutomationWorkflowContractMapperTests
{
    [Fact]
    public void MapsEveryReviewedFieldWithoutPersistingTransientTextInApprovedPlan()
    {
        var command = CreateCommand();

        var mapped = LocalAutomationWorkflowContractMapper.Map(command);
        var approved = AutomationPlanApprovalService.Approve(
            mapped.Proposal,
            mapped.ConfirmedProposalId,
            mapped.PlanId,
            mapped.OccurredAtUtc);

        Assert.Equal(command.Proposal.OriginalUserText, mapped.Proposal.OriginalUserText);
        Assert.Equal(AutomationIntentLanguage.Persian, mapped.Proposal.DetectedLanguage);
        Assert.Equal(AutomationPlanTriggerKind.Press, mapped.Proposal.DetectedTrigger!.Kind);
        Assert.Equal(command.Proposal.DetectedTrigger!.DeviceId, mapped.Proposal.DetectedTrigger.DeviceId);
        Assert.Equal(AutomationPlanActionType.InsertText, Assert.Single(mapped.Proposal.Steps).ActionType);
        Assert.Equal(command.Proposal.Steps[0].TextValue, mapped.Proposal.Steps[0].TextValue);
        Assert.Equal(command.PlanOperationId, mapped.PlanOperationId);
        Assert.Equal(command.PromotionOperationId, mapped.PromotionOperationId);
        Assert.True(approved.IsApproved);
        Assert.DoesNotContain(
            approved.Plan!.GetType().GetProperties(),
            property => property.Name.Contains("Text", StringComparison.OrdinalIgnoreCase) &&
                        property.Name.Contains("User", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RejectsUnknownEnumEvenWhenCalledOutsidePipeDecoder()
    {
        var command = CreateCommand();
        command = command with
        {
            Proposal = command.Proposal with
            {
                DetectedLanguage = (AutomationIntentLanguageDto)999,
            },
        };

        Assert.Throws<InvalidDataException>(() => LocalAutomationWorkflowContractMapper.Map(command));
    }

    [Fact]
    public async Task AgentServiceInvokesExistingFacadeAndPersistsCompatibleBinding()
    {
        await using var factory = new InMemoryContextFactory();
        await factory.InitializeAsync(TestContext.Current.CancellationToken);
        var command = CreateCommand();

        var result = await new AgentLocalAutomationWorkflowCommandService(factory).ExecuteAsync(
            command,
            TestContext.Current.CancellationToken);
        var bindings = await new BindingRepository(factory).GetForDeviceAsync(
            "kbd_mapper",
            10,
            TestContext.Current.CancellationToken);

        Assert.Equal(LocalAutomationWorkflowStatus.Promoted, result.Status);
        Assert.Equal(command.BindingId, Assert.Single(bindings).Id);
    }

    private static LocalAutomationWorkflowCommandDto CreateCommand()
    {
        var proposalId = Guid.NewGuid();
        return new LocalAutomationWorkflowCommandDto(
            PipeProtocolConstants.LocalAutomationWorkflowSchemaVersion,
            new AutomationPlanProposalDto(
                proposalId,
                "این متن موقت است",
                AutomationIntentLanguageDto.Persian,
                new AutomationTriggerProposalDto(
                    AutomationPlanTriggerKindDto.Press,
                    "kbd_mapper",
                    0x4f,
                    0x61,
                    false),
                [
                    new AutomationPlanStepDto(
                        Guid.NewGuid(),
                        AutomationPlanActionTypeDto.InsertText,
                        AutomationPlanRunModeDto.Sequential,
                        10_000,
                        [],
                        TextValue: "متن تأییدشده"),
                ],
                AutomationExecutionPolicyDto.IgnoreWhileRunningAndStopOnFailure,
                [AutomationPermissionRequirementDto.InsertForegroundText],
                [],
                [AutomationPlanWarningDto.ForegroundKeyNotSuppressed],
                0.95m,
                "درج متن تأییدشده"),
            proposalId,
            Guid.NewGuid(),
            0,
            Guid.NewGuid(),
            Guid.NewGuid(),
            0,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateTimeOffset(2026, 7, 23, 0, 0, 0, TimeSpan.Zero));
    }

    private sealed class InMemoryContextFactory : IDbContextFactory<KeyDeckDbContext>, IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private DbContextOptions<KeyDeckDbContext>? options;

        internal async Task InitializeAsync(CancellationToken cancellationToken)
        {
            await connection.OpenAsync(cancellationToken);
            options = new DbContextOptionsBuilder<KeyDeckDbContext>()
                .UseSqlite(connection)
                .Options;
            await new DatabaseInitializer(this).InitializeAsync(cancellationToken);
        }

        public KeyDeckDbContext CreateDbContext() => new(
            options ?? throw new InvalidOperationException("The test database is not initialized."));

        public Task<KeyDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }

        public async ValueTask DisposeAsync()
        {
            SqliteConnection.ClearPool(connection);
            await connection.DisposeAsync();
        }
    }
}
