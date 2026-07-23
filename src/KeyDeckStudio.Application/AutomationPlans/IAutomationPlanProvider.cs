using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.AutomationPlans;

/// <summary>Produces inert proposals without executing, saving, or resolving resources.</summary>
public interface IAutomationPlanProvider
{
    /// <summary>Creates one proposal for explicit review.</summary>
    Task<AutomationPlanProposal> CreateProposalAsync(
        AutomationIntentRequest request,
        CancellationToken cancellationToken);
}
