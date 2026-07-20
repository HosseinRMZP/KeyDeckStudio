# KeyDeck Studio progress

Last updated: 2026-07-20

This is a stable Phase 0 / Phase 1 handoff. Phase 2+ work is not enabled, no
Driver is present, and the App and Agent do not require elevation.

## Completed

- Repository-local .NET 10 build and test workflow for the WPF App, Agent,
  Core, Application, Infrastructure, Windows integration, and Contracts.
- Current-user Named Pipe communication between the App and Agent, including
  framing, validation, bounded messages, and reconnect behavior.
- Windows Raw Input enumeration and normalization with physical-device
  identity, scan code, virtual key, extended flag, transition, repeat, and
  modifier information preserved.
- Physical keyboard grouping, device refresh/reconnect, selection restore,
  device nicknames, layout assignment, identify-by-key, and fail-closed device
  matching.
- Phase 1 `NonExclusivePerDevice` processing, bounded input/action queues,
  repeat control, runtime modes, diagnostics, and the emergency chord.
- SQLite persistence for bindings, device settings, and runtime settings.
  Saving a binding now enforces one active binding per physical key and removes
  legacy duplicates transactionally.
- Safe Phase 1 actions for opening Notepad, opening an approved application,
  playing an approved audio file, inserting text, adding delays, and running a
  reviewed flat sequence of 2-8 actions.
- Deterministic Persian/English smart-action proposal parsing. It only proposes
  supported Phase 1 actions for review; it does not generate or execute hidden
  arbitrary code.
- Visual keyboard designer with standalone Numpad, full-size ANSI, TKL ANSI,
  and generic ANSI layouts, live key highlighting, capture, unmapped-key
  feedback, action editing, and binding deletion.
- Dark gaming-oriented UI shell, Persian/English resources, focus/contrast
  smoke checks, and restart/reconnect/privacy integration coverage.
- `tools/scripts/Run-Phase1.ps1` now runs the existing Release build, matching
  the documented handoff workflow.

## Incomplete or intentionally deferred

- The final canonical post-restart two-keyboard hardware check is still manual:
  the mapped key on the external keyboard must trigger exactly once, while the
  equivalent laptop key must trigger zero times. Software tests cannot
  manufacture a trusted physical Raw Input device identity.
- Final visual polish, complete localization, richer profiles/layers, plugins,
  network AI, and other Phase 2+ features are intentionally deferred.
- Phase 1 acceptance must not be declared complete until the remaining physical
  check in `docs/MANUAL_TEST_PHASE1.md` is recorded.

## Remaining limitations and known issues

- Phase 1 is non-exclusive. A customized key can still perform its original
  foreground-application behavior in addition to its KeyDeck action. Reliable
  per-device suppression requires a separately reviewed Driver phase and is not
  implemented here. Hardware remapping to otherwise unused keys such as
  F13-F24 is the practical workaround when a keyboard supports it.
- Identical devices that expose no stable serial/container identity can remain
  ambiguous after unplug/replug; matching fails closed rather than silently
  selecting an unsafe device.
- The final Restore and Build could not reach NuGet's vulnerability-audit
  service and emitted seven `NU1900` warnings. Package restore and compilation
  both completed successfully. The warnings were not suppressed; rerun Restore
  with working NuGet connectivity to refresh the audit result.
- No Driver, certificate, privileged helper, or system-wide tool was created,
  built, installed, or tested.

## Latest Build and Test result

Executed from the repository root on 2026-07-19:

```powershell
.\tools\scripts\Invoke-RepoDotNet.ps1 restore KeyDeckStudio.sln --configfile NuGet.Config
.\tools\scripts\Invoke-RepoDotNet.ps1 build KeyDeckStudio.sln --configuration Release --no-restore
.\tools\scripts\Invoke-RepoDotNet.ps1 test KeyDeckStudio.sln --configuration Release --no-restore --no-build
```

- Restore: exit code 0; seven `NU1900` audit-service warnings.
- Build: exit code 0; 0 errors; seven `NU1900` audit-service warnings; no
  compiler/analyzer warnings were reported.
- Test: exit code 0; 203 total, 203 passed, 0 failed, 0 skipped; duration
  51.062 seconds.

## Continue exactly from here

Do not start a new feature. Complete the post-restart physical acceptance check:

1. Keep the external `VID_2516 PID_017F` keyboard connected and use the saved
   Numpad 1 (`scan 0x4F`) binding to Notepad.
2. Start the Release build with `.\tools\scripts\Run-Phase1.ps1` and verify that
   the selected external device and binding were restored.
3. Press the mapped key once on the external keyboard. Exactly one Notepad
   action must complete.
4. Close Notepad, then press the physically equivalent key three times on the
   laptop keyboard. No Notepad action may run.
5. Record the anonymized result in `docs/PHASE1_VERIFICATION_STATUS.md` and the
   evidence table in `docs/MANUAL_TEST_PHASE1.md`. If it fails, diagnose only
   the Phase 1 identity/restore path; do not begin Phase 2 work.

## Important project files

- `AGENTS.md` - repository safety and completion rules.
- `README.md` - project overview and entry points.
- `docs/ARCHITECTURE.md` and `docs/adr/` - architecture and durable decisions.
- `docs/PHASE1_VERIFICATION_STATUS.md` - current verification evidence.
- `docs/MANUAL_TEST_PHASE1.md` - required real-hardware acceptance procedure.
- `src/KeyDeckStudio.App/ViewModels/MainViewModel.cs` - primary App state and
  commands.
- `src/KeyDeckStudio.App/Views/KeyboardDesignerView.xaml` - keyboard designer UI.
- `src/KeyDeckStudio.Agent/Ipc/AgentRequestHandler.cs` - validated Agent request
  handling.
- `src/KeyDeckStudio.Application/Input/KeyEventProcessor.cs` - normalized input
  matching and dispatch decisions.
- `src/KeyDeckStudio.Infrastructure/Persistence/BindingRepository.cs` - binding
  persistence and single-binding enforcement.
- `src/KeyDeckStudio.Windows/Input/RawInputKeyboardSource.cs` and
  `RawInputKeyboardDeviceGrouper.cs` - Windows Raw Input and device grouping.
- `src/KeyDeckStudio.Windows/Processes/ProcessActionLauncher.cs` - supported
  action execution boundary.
- `tests/` - unit and integration coverage.
- `tools/scripts/Run-Phase1.ps1` - repo-local manual launch entry point.

## Run commands

Build and test:

```powershell
.\tools\scripts\Build.ps1
.\tools\scripts\Test.ps1
```

Run the App (it starts/connects to the Agent and stores verification data only
under `.artifacts/manual-data`):

```powershell
.\tools\scripts\Run-Phase1.ps1
```

Run the Agent by itself:

```powershell
$env:KEYDECKSTUDIO_DATA_ROOT = (Join-Path (Get-Location) '.artifacts\manual-data')
.\tools\scripts\Invoke-RepoDotNet.ps1 run --project src/KeyDeckStudio.Agent/KeyDeckStudio.Agent.csproj --configuration Release --no-build --no-launch-profile
```

Run the App against an already running Agent:

```powershell
$env:KEYDECKSTUDIO_DATA_ROOT = (Join-Path (Get-Location) '.artifacts\manual-data')
.\tools\scripts\Invoke-RepoDotNet.ps1 run --project src/KeyDeckStudio.App/KeyDeckStudio.App.csproj --configuration Release --no-build --no-launch-profile
```
