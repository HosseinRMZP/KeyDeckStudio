using System.Diagnostics;
using System.IO.Pipes;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AgentHandshakeTests
{
    [Fact(Timeout = 60_000)]
    public async Task AppOpensAndStartsAgentWhenAgentIsAbsent()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        Assert.True(File.Exists(appExecutable), $"App executable not found at {appExecutable}");

        var instanceId = $"app_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "app-test-data", Guid.NewGuid().ToString("N"));
        var uiSmokeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var uiSmokeReady = new EventWaitHandle(
            initialState: false,
            EventResetMode.ManualReset,
            uiSmokeEventName);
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
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = uiSmokeEventName,
            },
            ArgumentList =
            {
                "--smoke-open-keyboard-designer",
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
            await OpenKeyboardDesignerAsync(process, uiSmokeReady);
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

    [Fact(Timeout = 45_000)]
    public async Task ColdStartStaysResponsiveAndRecoversWhenAgentStartsLater()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var agentExecutable = LocateSiblingExecutable("KeyDeckStudio.Agent", "KeyDeckStudio.Agent.exe");
        var instanceId = $"cold_start_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "cold-start-test-data", Guid.NewGuid().ToString("N"));
        var unavailableEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var recoveredEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var unavailable = new EventWaitHandle(false, EventResetMode.ManualReset, unavailableEventName);
        using var recovered = new EventWaitHandle(false, EventResetMode.ManualReset, recoveredEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        var startupTimer = Stopwatch.StartNew();
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_COLD_START_UNAVAILABLE_SMOKE_EVENT"] = unavailableEventName,
                ["KEYDECKSTUDIO_COLD_START_RECOVERED_SMOKE_EVENT"] = recoveredEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-observe-cold-start",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(unavailable, appProcess, "bounded unavailable cold start");
            Assert.True(
                startupTimer.Elapsed < TimeSpan.FromSeconds(5),
                $"Unavailable startup took {startupTimer.Elapsed.TotalSeconds:F2} seconds.");
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);
            Assert.NotEqual(nint.Zero, appProcess.MainWindowHandle);

            agentProcess = Process.Start(new ProcessStartInfo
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
            Assert.NotNull(agentProcess);

            await WaitForSmokeEventAsync(recovered, appProcess, "delayed Agent recovery");
            var snapshot = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(snapshot.IsSuccess, snapshot.ErrorMessage);
            Assert.Equal(agentProcess.Id, snapshot.Snapshot!.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);

            closeRequest.Set();
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await appProcess.WaitForExitAsync(closeTimeout.Token);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 45_000)]
    public async Task RapidModeClicksProduceOneAgentConfirmedTransition()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var instanceId = $"mode_handshake_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "mode-handshake-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-mode-handshake",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(ready, appProcess, "global-mode command handshake");
            var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(response.IsSuccess, response.ErrorMessage);
            Assert.Equal(GlobalOperatingModeDto.Paused, response.Snapshot!.Mode);
            agentProcess = Process.GetProcessById(response.Snapshot.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);

            closeRequest.Set();
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await appProcess.WaitForExitAsync(closeTimeout.Token);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 45_000)]
    public async Task RapidCaptureClicksProduceOneConfirmedStartAndCancel()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var instanceId = $"capture_handshake_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "capture-handshake-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-capture-handshake",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(ready, appProcess, "capture start/cancel handshake");
            var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(response.IsSuccess, response.ErrorMessage);
            Assert.NotNull(response.Snapshot!.SelectedDeviceId);
            Assert.False(response.Snapshot.IsCaptureActive);
            agentProcess = Process.GetProcessById(response.Snapshot.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);

            closeRequest.Set();
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await appProcess.WaitForExitAsync(closeTimeout.Token);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 45_000)]
    public async Task RapidBindingSaveDeleteClicksProduceOneConfirmedMutation()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var instanceId = $"binding_handshake_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "binding-handshake-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-binding-mutation-handshake",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(ready, appProcess, "binding save/delete handshake");
            var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(response.IsSuccess, response.ErrorMessage);
            Assert.NotNull(response.Snapshot!.SelectedDeviceId);
            Assert.Empty(response.Snapshot.Bindings);
            agentProcess = Process.GetProcessById(response.Snapshot.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);

            closeRequest.Set();
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await appProcess.WaitForExitAsync(closeTimeout.Token);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 45_000)]
    public async Task RapidDeviceRenameLayoutClicksProduceOneConfirmedMutation()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var instanceId = $"device_settings_handshake_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "device-settings-handshake-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-device-settings-handshake",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(ready, appProcess, "device rename/layout handshake");
            var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(response.IsSuccess, response.ErrorMessage);
            var selectedId = Assert.IsType<string>(response.Snapshot!.SelectedDeviceId);
            var selected = Assert.Single(response.Snapshot.Devices, device => device.Id == selectedId);
            Assert.Equal("Handshake smoke keyboard", selected.Nickname);
            Assert.Equal("full-size-ansi-104", selected.LayoutId);
            agentProcess = Process.GetProcessById(response.Snapshot.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);

            closeRequest.Set();
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await appProcess.WaitForExitAsync(closeTimeout.Token);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 45_000)]
    public async Task RapidScanIdentifyInputProducesOneBoundedLifecycle()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var instanceId = $"scan_identify_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "scan-identify-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-scan-identify-lifecycle",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(ready, appProcess, "scan/identify lifecycle");
            var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(response.IsSuccess, response.ErrorMessage);
            Assert.NotNull(response.Snapshot!.SelectedDeviceId);
            agentProcess = Process.GetProcessById(response.Snapshot.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
            Assert.True(appProcess.Responding);

            closeRequest.Set();
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await appProcess.WaitForExitAsync(closeTimeout.Token);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    private static async Task OpenKeyboardDesignerAsync(
        Process process,
        EventWaitHandle uiSmokeReady)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (uiSmokeReady.WaitOne(TimeSpan.FromMilliseconds(100)))
            {
                return;
            }

            await Task.Yield();
            process.Refresh();
            Assert.False(process.HasExited);
        }

        Assert.Fail("Keyboard Designer did not finish loading in smoke-test mode.");
    }

    [Fact(Timeout = 60_000)]
    public async Task ClosingAndReopeningAppKeepsOriginalAgentAlive()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var instanceId = $"app_close_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "app-close-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? firstApp = null;
        Process? reopenedApp = null;
        Process? agentProcess = null;

        Process StartApp() => Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-app-close-lifecycle",
            },
        }) ?? throw new InvalidOperationException("The App process could not be started.");

        try
        {
            firstApp = StartApp();
            await WaitForSmokeEventAsync(ready, firstApp, "App-close lifecycle preparation");
            var initial = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(initial.IsSuccess, initial.ErrorMessage);
            Assert.NotNull(initial.Snapshot!.SelectedDeviceId);
            var selectedDeviceId = initial.Snapshot.SelectedDeviceId;
            var agentProcessId = initial.Snapshot.Diagnostics.AgentProcessId;
            agentProcess = Process.GetProcessById(agentProcessId);

            closeRequest.Set();
            using (var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                try
                {
                    await firstApp.WaitForExitAsync(closeTimeout.Token);
                }
                catch (OperationCanceledException exception)
                {
                    firstApp.Refresh();
                    throw new InvalidOperationException(
                        $"The App did not exit after its close request; handle={firstApp.MainWindowHandle}, responding={firstApp.Responding}.",
                        exception);
                }
            }

            var surviving = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(surviving.IsSuccess, surviving.ErrorMessage);
            Assert.Equal(agentProcessId, surviving.Snapshot!.Diagnostics.AgentProcessId);
            Assert.Equal(selectedDeviceId, surviving.Snapshot.SelectedDeviceId);

            ready.Reset();
            reopenedApp = StartApp();
            await WaitForSmokeEventAsync(ready, reopenedApp, "reopened App lifecycle preparation");
            var reconnected = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(reconnected.IsSuccess, reconnected.ErrorMessage);
            Assert.Equal(agentProcessId, reconnected.Snapshot!.Diagnostics.AgentProcessId);
            Assert.Equal(selectedDeviceId, reconnected.Snapshot.SelectedDeviceId);
            Assert.False(agentProcess.HasExited);

            closeRequest.Set();
            using var reopenedCloseTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await reopenedApp.WaitForExitAsync(reopenedCloseTimeout.Token);
        }
        finally
        {
            foreach (var appProcess in new[] { firstApp, reopenedApp })
            {
                if (appProcess is null)
                {
                    continue;
                }

                if (!appProcess.HasExited)
                {
                    _ = appProcess.CloseMainWindow();
                    using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    try
                    {
                        await appProcess.WaitForExitAsync(exitTimeout.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        appProcess.Kill(entireProcessTree: true);
                        await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
                    }
                }

                appProcess.Dispose();
            }

            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task SimultaneousLaunchesKeepOneAppAndOneAuthoritativeAgent()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var agentExecutable = LocateSiblingExecutable("KeyDeckStudio.Agent", "KeyDeckStudio.Agent.exe");
        var instanceId = $"single_instance_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "single-instance-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var closeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var closeRequest = new EventWaitHandle(false, EventResetMode.AutoReset, closeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? firstAgentCandidate = null;
        Process? secondAgentCandidate = null;
        Process? authoritativeAgent = null;
        Process? primaryApp = null;
        Process? duplicateApp = null;

        Process StartAgent() => Process.Start(new ProcessStartInfo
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
        }) ?? throw new InvalidOperationException("The Agent process could not be started.");

        Process StartApp() => Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_APP_CLOSE_SMOKE_EVENT"] = closeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-app-close-lifecycle",
            },
        }) ?? throw new InvalidOperationException("The App process could not be started.");

        try
        {
            firstAgentCandidate = StartAgent();
            secondAgentCandidate = StartAgent();
            var initial = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(initial.IsSuccess, initial.ErrorMessage);
            var authoritativeProcessId = initial.Snapshot!.Diagnostics.AgentProcessId;
            authoritativeAgent = Process.GetProcessById(authoritativeProcessId);
            var rejectedAgent = firstAgentCandidate.Id == authoritativeProcessId
                ? secondAgentCandidate
                : firstAgentCandidate;
            Assert.Contains(authoritativeProcessId, new[] { firstAgentCandidate.Id, secondAgentCandidate.Id });
            using (var rejectedAgentTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                await rejectedAgent.WaitForExitAsync(rejectedAgentTimeout.Token);
            }

            Assert.Equal(0, rejectedAgent.ExitCode);
            Assert.False(authoritativeAgent.HasExited);

            primaryApp = StartApp();
            await WaitForSmokeEventAsync(ready, primaryApp, "primary App single-instance preparation");
            primaryApp.Refresh();
            Assert.False(primaryApp.HasExited);
            Assert.NotEqual(nint.Zero, primaryApp.MainWindowHandle);

            duplicateApp = StartApp();
            using (var duplicateAppTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                await duplicateApp.WaitForExitAsync(duplicateAppTimeout.Token);
            }

            Assert.Equal(0, duplicateApp.ExitCode);
            primaryApp.Refresh();
            Assert.False(primaryApp.HasExited);
            Assert.NotEqual(nint.Zero, primaryApp.MainWindowHandle);

            var final = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(final.IsSuccess, final.ErrorMessage);
            Assert.Equal(authoritativeProcessId, final.Snapshot!.Diagnostics.AgentProcessId);
            Assert.Equal(initial.Snapshot.Mode, final.Snapshot.Mode);
            Assert.False(authoritativeAgent.HasExited);

            closeRequest.Set();
            using var primaryCloseTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await primaryApp.WaitForExitAsync(primaryCloseTimeout.Token);
        }
        finally
        {
            foreach (var appProcess in new[] { primaryApp, duplicateApp })
            {
                if (appProcess is null)
                {
                    continue;
                }

                if (!appProcess.HasExited)
                {
                    appProcess.Kill(entireProcessTree: true);
                    await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
                }

                appProcess.Dispose();
            }

            authoritativeAgent ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, authoritativeAgent);
            authoritativeAgent?.Dispose();
            firstAgentCandidate?.Dispose();
            secondAgentCandidate?.Dispose();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 45_000)]
    public async Task AppAccessibilityLayoutLocalizationAndDeviceSelectionSmokeCheckPasses()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        Assert.True(File.Exists(appExecutable), $"App executable not found at {appExecutable}");

        var instanceId = $"accessibility_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "accessibility-test-data", Guid.NewGuid().ToString("N"));
        var smokeEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var smokeReady = new EventWaitHandle(false, EventResetMode.ManualReset, smokeEventName);
        Directory.CreateDirectory(dataRoot);
        Process? agentProcess = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_UI_SMOKE_EVENT"] = smokeEventName,
            },
            ArgumentList =
            {
                "--smoke-verify-accessibility-layout",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(smokeReady, appProcess, "accessibility/layout verification");
            var snapshotResponse = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(snapshotResponse.IsSuccess, snapshotResponse.ErrorMessage);
            agentProcess = Process.GetProcessById(snapshotResponse.Snapshot!.Diagnostics.AgentProcessId);
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
        }
        finally
        {
            agentProcess ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, agentProcess);
            agentProcess?.Dispose();

            if (!appProcess.HasExited)
            {
                _ = appProcess.CloseMainWindow();
                using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try
                {
                    await appProcess.WaitForExitAsync(exitTimeout.Token);
                }
                catch (OperationCanceledException)
                {
                    appProcess.Kill(entireProcessTree: true);
                    await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
                }
            }

            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task AgentRestartRestoresDisconnectedSelectionAndBinding()
    {
        var agentExecutable = LocateSiblingExecutable("KeyDeckStudio.Agent", "KeyDeckStudio.Agent.exe");
        Assert.True(File.Exists(agentExecutable), $"Agent executable not found at {agentExecutable}");

        var dataRoot = Path.Combine(AppContext.BaseDirectory, "restart-test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var selectedDeviceId = $"kbd_missing_{Guid.NewGuid():N}";
        var expectedBinding = new KeyBinding(
            Guid.NewGuid(),
            selectedDeviceId,
            new KeyTrigger(
                0x4F,
                0x61,
                IsExtended: false,
                KeyTransition.Down,
                KeyModifiers.NumLock),
            LaunchApplicationAction.CreateNotepad());

        try
        {
            var resolver = CreateResolverForDataRoot(dataRoot);
            var factory = new KeyDeckDbContextFactory(resolver);
            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);
            await new AppSettingsStore(factory).SetSelectedDeviceIdAsync(
                selectedDeviceId,
                TestContext.Current.CancellationToken);
            await new BindingRepository(factory).UpsertAsync(
                expectedBinding,
                TestContext.Current.CancellationToken);

            for (var restart = 0; restart < 2; restart++)
            {
                var instanceId = $"restart_{restart}_{Guid.NewGuid():N}";
                var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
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
                    var response = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
                    Assert.True(response.IsSuccess, response.ErrorMessage);
                    var snapshot = Assert.IsType<AgentSnapshotDto>(response.Snapshot);
                    Assert.Equal(selectedDeviceId, snapshot.SelectedDeviceId);
                    Assert.DoesNotContain(
                        snapshot.Devices,
                        device => string.Equals(device.Id, selectedDeviceId, StringComparison.Ordinal));
                    var binding = Assert.Single(snapshot.Bindings);
                    Assert.Equal(expectedBinding.Id, binding.Id);
                    Assert.Equal(selectedDeviceId, binding.DeviceId);
                    Assert.Equal((ushort)0x4F, binding.Trigger.ScanCode);
                    Assert.Equal((ushort)0x61, binding.Trigger.VirtualKey);
                    Assert.False(binding.Trigger.IsExtended);
                    Assert.Equal(KeyTransitionDto.Down, binding.Trigger.Transition);
                    Assert.Equal(KeyModifiersDto.NumLock, binding.Trigger.Modifiers);
                    Assert.Equal(BindingActionKindDto.Notepad, binding.ActionKind);
                    Assert.True(binding.IsEnabled);
                    Assert.False(binding.AllowRepeat);
                    Assert.Null(snapshot.Diagnostics.LastActionResult);
                }
                finally
                {
                    await StopOwnedAgentAsync(pipeName, process);
                }
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task KeyboardDesignerFailsClosedAndRestoresStateAcrossAgentReconnect()
    {
        var appExecutable = LocateSiblingExecutable("KeyDeckStudio.App", "KeyDeckStudio.App.exe");
        var agentExecutable = LocateSiblingExecutable("KeyDeckStudio.Agent", "KeyDeckStudio.Agent.exe");
        Assert.True(File.Exists(appExecutable), $"App executable not found at {appExecutable}");
        Assert.True(File.Exists(agentExecutable), $"Agent executable not found at {agentExecutable}");

        var instanceId = $"reconnect_test_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "reconnect-test-data", Guid.NewGuid().ToString("N"));
        var readyEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var disconnectedEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        var reconnectedEventName = $"Local\\KeyDeckStudio.UiSmoke.{Guid.NewGuid():N}";
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, readyEventName);
        using var disconnected = new EventWaitHandle(false, EventResetMode.ManualReset, disconnectedEventName);
        using var reconnected = new EventWaitHandle(false, EventResetMode.ManualReset, reconnectedEventName);
        Directory.CreateDirectory(dataRoot);
        Process? currentAgent = null;
        using var appProcess = Process.Start(new ProcessStartInfo
        {
            FileName = appExecutable,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(appExecutable)!,
            Environment =
            {
                [DataPathResolver.DataRootEnvironmentVariable] = dataRoot,
                [LocalInstanceNames.InstanceIdEnvironmentVariable] = instanceId,
                ["KEYDECKSTUDIO_AGENT_RECONNECT_READY_SMOKE_EVENT"] = readyEventName,
                ["KEYDECKSTUDIO_AGENT_DISCONNECTED_SMOKE_EVENT"] = disconnectedEventName,
                ["KEYDECKSTUDIO_AGENT_RECONNECTED_SMOKE_EVENT"] = reconnectedEventName,
            },
            ArgumentList =
            {
                "--smoke-observe-agent-reconnect",
            },
        });
        Assert.NotNull(appProcess);

        try
        {
            await WaitForSmokeEventAsync(ready, appProcess, "Keyboard Designer reconnect preparation");
            var initialResponse = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(initialResponse.IsSuccess, initialResponse.ErrorMessage);
            Assert.NotNull(initialResponse.Snapshot!.SelectedDeviceId);
            currentAgent = Process.GetProcessById(initialResponse.Snapshot.Diagnostics.AgentProcessId);
            var originalAgentProcessId = currentAgent.Id;

            await StopOwnedAgentAsync(pipeName, currentAgent);
            currentAgent.Dispose();
            currentAgent = null;
            await WaitForSmokeEventAsync(disconnected, appProcess, "Agent disconnection");

            currentAgent = Process.Start(new ProcessStartInfo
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
            Assert.NotNull(currentAgent);

            var restartedResponse = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(restartedResponse.IsSuccess, restartedResponse.ErrorMessage);
            Assert.NotEqual(originalAgentProcessId, restartedResponse.Snapshot!.Diagnostics.AgentProcessId);
            await WaitForSmokeEventAsync(reconnected, appProcess, "Agent reconnection");
            appProcess.Refresh();
            Assert.False(appProcess.HasExited);
        }
        finally
        {
            currentAgent ??= await TryFindOwnedAgentAsync(pipeName);
            await StopOwnedAgentAsync(pipeName, currentAgent);
            currentAgent?.Dispose();

            if (!appProcess.HasExited)
            {
                _ = appProcess.CloseMainWindow();
                using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try
                {
                    await appProcess.WaitForExitAsync(exitTimeout.Token);
                }
                catch (OperationCanceledException)
                {
                    appProcess.Kill(entireProcessTree: true);
                    await appProcess.WaitForExitAsync(TestContext.Current.CancellationToken);
                }
            }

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

            var logPath = Path.Combine(dataRoot, "logs", "agent.jsonl");
            var log = await File.ReadAllTextAsync(logPath, TestContext.Current.CancellationToken);
            Assert.Contains("Raw Input registered", log, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.Hosting.Lifetime", log, StringComparison.Ordinal);
            Assert.DoesNotContain("Content root path", log, StringComparison.OrdinalIgnoreCase);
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

    [Fact(Timeout = 45_000)]
    public async Task ProductionAgentRejectsLocalWorkflowWithoutMutationOrTransientLogging()
    {
        var agentExecutable = LocateSiblingExecutable("KeyDeckStudio.Agent", "KeyDeckStudio.Agent.exe");
        Assert.True(File.Exists(agentExecutable), $"Agent executable not found at {agentExecutable}");

        var instanceId = $"workflow_gate_{Guid.NewGuid():N}";
        var pipeName = LocalInstanceNames.CreatePipeName(instanceId);
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "workflow-gate-data", Guid.NewGuid().ToString("N"));
        const string transientMarker = "TRANSIENT_INTENT_MUST_NOT_BE_LOGGED_7291";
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
            var initial = await SendWithRetryAsync(AgentRequestKind.GetSnapshot, pipeName);
            Assert.True(initial.IsSuccess, initial.ErrorMessage);

            var rejected = await SendAsync(
                CreateLocalWorkflowRequest(transientMarker),
                pipeName,
                TestContext.Current.CancellationToken);
            var subsequent = await SendAsync(
                AgentRequestKind.GetSnapshot,
                pipeName,
                TestContext.Current.CancellationToken);

            Assert.False(rejected.IsSuccess);
            Assert.Equal("FEATURE_DISABLED", rejected.ErrorCode);
            Assert.True(subsequent.IsSuccess, subsequent.ErrorMessage);
            Assert.Equal(process.Id, subsequent.Snapshot!.Diagnostics.AgentProcessId);

            await StopOwnedAgentAsync(pipeName, process);
            await AssertAutomationTablesEmptyAsync(dataRoot);
            var logPath = Path.Combine(dataRoot, "logs", "agent.jsonl");
            var log = File.Exists(logPath)
                ? await File.ReadAllTextAsync(logPath, TestContext.Current.CancellationToken)
                : string.Empty;
            Assert.DoesNotContain(transientMarker, log, StringComparison.Ordinal);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            SqliteConnection.ClearAllPools();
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

    private static async Task WaitForSmokeEventAsync(
        EventWaitHandle signal,
        Process appProcess,
        string operation)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            if (signal.WaitOne(TimeSpan.FromMilliseconds(100)))
            {
                return;
            }

            await Task.Yield();
            appProcess.Refresh();
            Assert.False(appProcess.HasExited, $"The App exited while waiting for {operation}.");
        }

        Assert.Fail($"The App did not observe {operation} within 12 seconds.");
    }

    private static async Task<AgentResponse> SendAsync(
        AgentRequestKind kind,
        string pipeName,
        CancellationToken cancellationToken)
    {
        var request = new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            kind);
        return await SendAsync(request, pipeName, cancellationToken);
    }

    private static async Task<AgentResponse> SendAsync(
        AgentRequest request,
        string pipeName,
        CancellationToken cancellationToken)
    {
        await using var pipe = new NamedPipeClientStream(
            ".",
            pipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(500, cancellationToken);
        await PipeMessageFraming.WriteAsync(pipe, PipeJsonProtocol.SerializeRequest(request), cancellationToken);
        var payload = await PipeMessageFraming.ReadAsync(pipe, cancellationToken);
        return PipeJsonProtocol.DeserializeResponse(payload);
    }

    private static AgentRequest CreateLocalWorkflowRequest(string transientIntent)
    {
        var proposalId = Guid.NewGuid();
        return new AgentRequest(
            PipeProtocolConstants.CurrentVersion,
            Guid.NewGuid(),
            AgentRequestKind.SubmitLocalAutomationWorkflow,
            LocalAutomationWorkflow: new LocalAutomationWorkflowCommandDto(
                PipeProtocolConstants.LocalAutomationWorkflowSchemaVersion,
                new AutomationPlanProposalDto(
                    proposalId,
                    transientIntent,
                    AutomationIntentLanguageDto.English,
                    new AutomationTriggerProposalDto(
                        AutomationPlanTriggerKindDto.Press,
                        "kbd_workflow_gate",
                        0x4f,
                        0x61,
                        false),
                    [
                        new AutomationPlanStepDto(
                            Guid.NewGuid(),
                            AutomationPlanActionTypeDto.OpenNotepad,
                            AutomationPlanRunModeDto.Sequential,
                            10_000,
                            []),
                    ],
                    AutomationExecutionPolicyDto.IgnoreWhileRunningAndStopOnFailure,
                    [AutomationPermissionRequirementDto.LaunchApplication],
                    [],
                    [AutomationPlanWarningDto.ForegroundKeyNotSuppressed],
                    1m,
                    "Open Notepad."),
                proposalId,
                Guid.NewGuid(),
                0,
                Guid.NewGuid(),
                Guid.NewGuid(),
                0,
                Guid.NewGuid(),
                Guid.NewGuid(),
                new DateTimeOffset(2026, 7, 23, 0, 0, 0, TimeSpan.Zero)));
    }

    private static async Task AssertAutomationTablesEmptyAsync(string dataRoot)
    {
        var databasePath = Path.Combine(dataRoot, "keydeckstudio.db");
        await using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM AutomationPlans) +
                (SELECT COUNT(*) FROM AutomationPlanBindingDrafts) +
                (SELECT COUNT(*) FROM AutomationPlanBindingPromotionReceipts) +
                (SELECT COUNT(*) FROM Bindings);
            """;
        var count = Assert.IsType<long>(
            await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, count);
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

    private static DataPathResolver CreateResolverForDataRoot(string dataRoot)
    {
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
            return new DataPathResolver();
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
        }
    }
}
