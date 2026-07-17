using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using KeyDeckStudio.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Ipc;

internal sealed partial class NamedPipeServerHostedService(
    AgentRequestHandler handler,
    IHostApplicationLifetime applicationLifetime,
    ILogger<NamedPipeServerHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using var pipe = CreatePipe();
            try
            {
                await pipe.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                requestCancellation.CancelAfter(RequestTimeout);
                await ProcessOneRequestAsync(pipe, requestCancellation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                LogRequestTimedOut(logger);
            }
            catch (Exception exception) when (exception is IOException or JsonException or InvalidDataException)
            {
                LogRequestRejected(logger, exception);
            }
        }
    }

    private async Task ProcessOneRequestAsync(Stream pipe, CancellationToken cancellationToken)
    {
        var payload = await PipeMessageFraming.ReadAsync(pipe, cancellationToken).ConfigureAwait(false);
        var request = PipeJsonProtocol.DeserializeRequest(payload);
        var response = await handler.HandleAsync(request, cancellationToken).ConfigureAwait(false);
        var responsePayload = PipeJsonProtocol.SerializeResponse(response);
        await PipeMessageFraming.WriteAsync(pipe, responsePayload, cancellationToken).ConfigureAwait(false);
        if (request.Kind == AgentRequestKind.Shutdown && response.IsSuccess)
        {
            await pipe.FlushAsync(cancellationToken).ConfigureAwait(false);
            applicationLifetime.StopApplication();
        }
    }

    private static NamedPipeServerStream CreatePipe() => new(
        LocalInstanceNames.ResolvePipeName(),
        PipeDirection.InOut,
        NamedPipeServerStream.MaxAllowedServerInstances,
        PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
        PipeProtocolConstants.MaximumMessageBytes + sizeof(int),
        PipeProtocolConstants.MaximumMessageBytes + sizeof(int));

    [LoggerMessage(EventId = 1211, Level = LogLevel.Warning, Message = "A named-pipe request exceeded the timeout.")]
    private static partial void LogRequestTimedOut(ILogger logger);

    [LoggerMessage(EventId = 1212, Level = LogLevel.Warning, Message = "A named-pipe request was rejected.")]
    private static partial void LogRequestRejected(ILogger logger, Exception exception);
}
