using System.Diagnostics;
using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.Application.Tests;

public sealed class PipeProtocolTests
{
    [Fact]
    public void ExplicitInstanceNamesAreIsolatedAndValidated()
    {
        const string instanceId = "integration_0123";
        using var currentProcess = Process.GetCurrentProcess();

        Assert.Equal(
            $"{PipeProtocolConstants.PipeName}.session_{currentProcess.SessionId}.{instanceId}",
            LocalInstanceNames.CreatePipeName(instanceId));
        Assert.Equal(
            $@"Local\KeyDeckStudio.Agent.v1.{instanceId}",
            LocalInstanceNames.CreateMutexName("Agent", instanceId));
        Assert.Throws<ArgumentException>(() => LocalInstanceNames.CreatePipeName("invalid/name"));
        Assert.Throws<ArgumentException>(() => LocalInstanceNames.CreateMutexName("Unknown", instanceId));
    }

    [Fact]
    public async Task RequestFramingAndJsonRoundTrips()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SetMode,
            Mode: GlobalOperatingModeDto.Disabled);
        var json = PipeJsonProtocol.SerializeRequest(request);

        await using var stream = new MemoryStream();
        await PipeMessageFraming.WriteAsync(stream, json, TestContext.Current.CancellationToken);
        stream.Position = 0;

        var framedJson = await PipeMessageFraming.ReadAsync(stream, TestContext.Current.CancellationToken);
        var roundTripped = PipeJsonProtocol.DeserializeRequest(framedJson);

        Assert.Equal(request, roundTripped);
    }

    [Fact]
    public async Task ResponseFramingAndJsonRoundTrips()
    {
        var response = AgentResponse.CreateFailure(Guid.NewGuid(), "device.not-found", "The selected device is unavailable.");
        var json = PipeJsonProtocol.SerializeResponse(response);

        await using var stream = new MemoryStream();
        await PipeMessageFraming.WriteAsync(stream, json, TestContext.Current.CancellationToken);
        stream.Position = 0;

        var framedJson = await PipeMessageFraming.ReadAsync(stream, TestContext.Current.CancellationToken);
        var roundTripped = PipeJsonProtocol.DeserializeResponse(framedJson);

        Assert.Equal(response, roundTripped);
    }

    [Fact]
    public async Task OversizedWritePayloadIsRejected()
    {
        var payload = new byte[PipeProtocolConstants.MaximumMessageBytes + 1];
        await using var stream = new MemoryStream();

        await Assert.ThrowsAsync<InvalidDataException>(
            () => PipeMessageFraming.WriteAsync(stream, payload, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TruncatedReadPayloadIsRejected()
    {
        byte[] truncatedFrame = [4, 0, 0, 0, 1, 2];
        await using var stream = new MemoryStream(truncatedFrame);

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => PipeMessageFraming.ReadAsync(stream, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void InvalidSnapshotEnumsAreRejectedBeforeSerialization()
    {
        var snapshot = new AgentSnapshotDto(
            (GlobalOperatingModeDto)999,
            SelectedDeviceId: null,
            IsCaptureActive: false,
            CapturedKey: null,
            Devices: [],
            Bindings: [],
            new DiagnosticDto(
                Environment.ProcessId,
                InputRegistered: true,
                QueueLength: 0,
                DroppedInputEvents: 0,
                LastKeyEvent: null,
                new ActionResultDto((ActionExecutionStatusDto)999, "invalid", ErrorCode: null),
                RecentError: null));
        var response = AgentResponse.CreateSuccess(Guid.NewGuid(), snapshot);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeResponse(response));
    }

    [Fact]
    public void UnknownRequestKindIsRejectedBeforeSerialization()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            (AgentRequestKind)999);

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }

    [Fact]
    public void PayloadForDifferentOperationIsRejectedBeforeSerialization()
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.GetSnapshot,
            DeviceId: "kbd_unexpected_payload");

        Assert.Throws<InvalidDataException>(() => PipeJsonProtocol.SerializeRequest(request));
    }
}
