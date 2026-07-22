using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.Services;

internal interface IAgentClient
{
    Task<AgentResponse> SendAsync(
        AgentRequest request,
        CancellationToken cancellationToken,
        TimeSpan? timeoutOverride = null);
}
