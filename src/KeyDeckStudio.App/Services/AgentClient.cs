using System.IO;
using System.IO.Pipes;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.Services;

internal sealed class AgentClient : IDisposable
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(4);
    private readonly SemaphoreSlim requestGate = new(1, 1);

    public async Task<AgentResponse> SendAsync(AgentRequest request, CancellationToken cancellationToken)
    {
        await requestGate.WaitAsync(cancellationToken);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(OperationTimeout);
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
