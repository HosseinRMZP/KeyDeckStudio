using System.Diagnostics;
using System.IO.Pipes;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Infrastructure.Persistence;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AgentHandshakeTests
{
    [Fact(Timeout = 30_000)]
    public async Task AppOpensAndStartsAgentWhenAgentIsAbsent()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        Assert.True(File.Exists(appExecutable), $"App executable not found at {appExecutable}");

        var instanceId = $"app_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "app-test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
            },
        });
        Assert.NotNull(process);

        try
        {
            var snapshotResponse = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(snapshotResponse.IsSuccess, snapshotResponse.ErrorMessage);
            Assert.NotNull(snapshotResponse.Snapshot);
            agentProcess = Process.GetProcessById(snapshotResponse.Snapshot.Diagnostics.AgentProcessId);
            Assert.False(process.HasExited);

            for (var attempt = 0; attempt < 20 && process.MainWindowHandle == nint.Zero; attempt++)
            {
                await Task.Delay(100, TestContext.Current.CancellationToken);
                process.Refresh();
            }

            Assert.NotEqual(nint.Zero, process.MainWindowHandle);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);

            if (!process.HasExited)
            {
                _ = process.CloseMainWindow();
                using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try
                {
                    await process.WaitForExitAsync(exitTimeout.Token);
                }
                catch (OperationCanceledException)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(TestContext.Current.CancellationToken);
                }
            }

            agentProcess?.Dispose();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task SameUserClientCanReadAgentSnapshotAndShutdown()
    {
        var agentExecutable = LocateSiblingExecutable("KeyDeckStudio.Agent", "KeyDeckStudio.Agent.exe");
        Assert.True(File.Exists(agentExecutable), $"Agent executable not found at {agentExecutable}");

        var instanceId = $"agent_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "agent-test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = agentExecutable,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(agentExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
            },
        });
        Assert.NotNull(process);

        try
        {
            var snapshotResponse = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(snapshotResponse.IsSuccess, snapshotResponse.ErrorMessage);
            Assert.NotNull(snapshotResponse.Snapshot);
            Assert.True(snapshotResponse.Snapshot.Diagnostics.InputRegistered);
            Assert.Equal(process.Id, snapshotResponse.Snapshot.Diagnostics.AgentProcessId);

            _ = await SendAsync(AgentRequestKind.Shutdown, pipeName, TestContext.Current.CancellationToken);
            using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await process.WaitForExitAsync(exitTimeout.Token);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    private static async Task<AgentResponse> SendWithRetryAsync(
        AgentRequestKind kind,
        string pipeName,
        int maximumAttempts = 40)
    {
        Exception? lastError = null;
        for (var attempt = 0; attempt < maximumAttempts; attempt++)
        {
            try
            {
                return await SendAsync(kind, pipeName, CancellationToken.None);
            }
            catch (Exception exception) when (exception is IOException or TimeoutException)
            {
                lastError = exception;
                await Task.Delay(250);
            }
        }

        throw new InvalidOperationException("The Agent pipe did not become available.", lastError);
    }

    private static async Task<AgentResponse> SendAsync(
        AgentRequestKind kind,
        string pipeName,
        CancellationToken cancellationToken)
    {
        await using var pipe = new NamedPipeClientStream(
            ".",
            pipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(500, cancellationToken);
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            kind);
        await PipeMessageFraming.WriteAsync(pipe, PipeJsonProtocol.SerializeRequest(request), cancellationToken);
        var payload = await PipeMessageFraming.ReadAsync(pipe, cancellationToken);
        return PipeJsonProtocol.DeserializeResponse(payload);
    }

    private static async Task<Process?> TryFindOwnedAgentAsync(string pipeName)
    {
        try
        {
            var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName, maximumAttempts: 4);
            return response.IsSuccess && response.Snapshot is not null
                ? Process.GetProcessById(response.Snapshot.Diagnostics.AgentProcessId)
                : null;
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private static async Task StopOwnedAgentAsync(string pipeName, Process? agentProcess)
    {
        try
        {
            using var shutdownTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            _ = await SendAsync(AgentRequestKind.Shutdown, pipeName, shutdownTimeout.Token);
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or OperationCanceledException)
        {
            // The isolated Agent may already be stopped or may not have reached IPC startup.
        }

        if (agentProcess is null || agentProcess.HasExited)
        {
            return;
        }

        using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await agentProcess.WaitForExitAsync(exitTimeout.Token);
        }
        catch (OperationCanceledException)
        {
            agentProcess.Kill(entireProcessTree: true);
            await agentProcess.WaitForExitAsync();
        }
    }

    private static string LocateSiblingExecutable(string projectName, string executableName)
    {
        var targetDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var configurationDirectory = targetDirectory.Parent!;
        var platformDirectory = configurationDirectory.Parent!;
        var projectDirectory = platformDirectory.Parent!;
        var binDirectory = projectDirectory.Parent!;
        return Path.Combine(
            binDirectory.FullName,
            projectName,
            platformDirectory.Name,
            configurationDirectory.Name,
            targetDirectory.Name,
            executableName);
    }
}
