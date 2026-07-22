using System.IO;
using System.IO.Pipes;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.Services;

internal sealed class AgentClient : IAgentClient, IDisposable
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(4);
    private readonly SemaphoreSlim requestGate = new(1, 1);

    public async Task<AgentResponse> SendAsync(
        AgentRequest request,
        CancellationToken cancellationToken,
        TimeSpan? timeoutOverride = null)
    {
        var operationTimeout = timeoutOverride ?? OperationTimeout;
        if (operationTimeout <= TimeSpan.Zero || operationTimeout > OperationTimeout)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeoutOverride),
                "The Agent timeout must be positive and cannot exceed four seconds.");
        }

        await requestGate.WaitAsync(cancellationToken);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(operationTimeout);
            await using var pipe = new NamedPipeClientStream(
                ".",
                LocalInstanceNames.ResolvePipeName(),
                PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(timeout.Token);

            var requestPayload = PipeJsonProtocol.SerializeRequest(request);
            await PipeMessageFraming.WriteAsync(pipe, requestPayload, timeout.Token);
            var responsePayload = await PipeMessageFraming.ReadAsync(pipe, timeout.Token);
            var response = PipeJsonProtocol.DeserializeResponse(responsePayload);
            if (response.RequestId != request.RequestId)
            {
                throw new InvalidDataException("The Agent returned an unexpected correlation identifier.");
            }

            return response;
        }
        finally
        {
            requestGate.Release();
        }
    }

    public void Dispose() => requestGate.Dispose();
}
