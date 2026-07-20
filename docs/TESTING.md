# Testing strategy

## Principle

Automated tests prove deterministic parsing, domain rules, persistence, and IPC behavior. They cannot prove that Windows exposes two physical keyboards distinctly on a particular machine. Phase 1 is therefore complete only after both automated verification and the real-hardware procedure in `MANUAL_TEST_PHASE1.md`.

The current evidence ledger, including guided hardware observations and remaining manual gates, is
maintained in `PHASE1_VERIFICATION_STATUS.md`.

No test in Phase 0/1 may create, install, query through, or depend on a custom Driver. Tests run unelevated and must not change files outside the repository when the verification override is active.

Process integration tests use a unique `KEYDECKSTUDIO_INSTANCE_ID` in addition to a unique repository-local data root. The derived pipe and mutex names prevent a test from connecting to, stopping, or sharing persistence with a normal App/Agent instance.

## Reproducible commands

From the repository root on Windows x64, use the repository wrappers so CLI state, packages, caches, AppData, LocalAppData, and temporary files stay below `.artifacts`:

```powershell
.\tools\scripts\Build.ps1
.\tools\scripts\Test.ps1
```

`Build.ps1` performs a Release build (and restore/audit as needed). `Test.ps1` performs an explicit restore followed by the Release test run. Record exact exit codes and failures. A restore warning, skipped hardware check, or manual observation must not be reported as a passing automated test.

## Repository-local verification data

Production defaults to `%LOCALAPPDATA%\KeyDeckStudio`. Tests and manual checks override the complete data root so verification does not read or alter the user's normal profile:

```powershell
$env:KEYDECKSTUDIO_DATA_ROOT = Join-Path (Get-Location) '.artifacts\manual-data'
```

Test fixtures should allocate a unique child directory under `.artifacts/test-data` (or the test runner's repository-local results directory), create it explicitly, and dispose their own files. Never point a cleanup routine at `%LOCALAPPDATA%`, the repository root, `$HOME`, or an unresolved environment value. The override value is not a production migration mechanism.

## Test layers

### Unit tests

Unit tests are platform-independent unless explicitly placed in the Windows test project. Required Phase 1 coverage includes:

- stable fingerprint construction, runtime-handle removal/reuse epochs, and single registration ownership;
- x64 Raw Input ABI layout, recorded-byte parsing, and key normalization vectors;
- main-row versus numpad distinction using scan code and extended flag;
- repeat suppression, per-device modifier state, capture rules, and emergency-shortcut repeat handling;
- operational state transitions and rejection of actions while Disabled;
- binding validation and selected-device matching;
- bounded-input overflow behavior;
- framed/strict JSON IPC round trips, size limits, truncated frames, enum validation, and isolated instance names;
- process-launch allowlisting, absolute path resolution, argument rejection, no-shell behavior, and pre-start cancellation;
- persisted version/schema validation and common secret-value redaction.

Unit tests use fake process launchers and repositories plus synthetic device/input data. They must not open a real Notepad window.

### Integration tests

Integration tests cover:

- SQLite migration, binding reload, selected-device reload, and corrupted-record rejection in a unique local fixture directory;
- successful same-user Named Pipe snapshot/shutdown against a real Agent process;
- WPF App startup of an absent Agent in an isolated process/data instance;
- WPF smoke-mode navigation to **Keyboard Designer** in an isolated App process, including
  deferred template and application-resource resolution, while asserting that the App remains alive;
- process-level Agent restart against one isolated SQLite store, proving that a disconnected
  selected-device identity and its binding are restored without attaching to an unrelated device;
- App-observed Agent disconnect/reconnect while the same App process remains alive, proving that
  polling leaves the unavailable state and accepts a fresh Agent snapshot after recovery;
- WPF minimum-window accessibility/layout smoke verification: native tab stops for buttons,
  combo boxes, and text boxes; explicit button focus border; dark-theme contrast thresholds; and
  a left-to-right physical keyboard canvas while the surrounding window is right-to-left;
- no additional Phase 1 external-service integration is implied by the unit-style Agent/processor tests listed above.

Protocol framing and validation have negative automated tests. The server is constructed with `PipeOptions.CurrentUserOnly`, but a separate cross-SID Windows-account denial test was not executed in this run; the same-user integration test must not be misreported as that evidence.

### Hardware/manual tests

The manual hardware procedure is non-blocking in CI and requires an interactive Windows session. It covers device enumeration, reconnect, physical source separation, NumLock/numpad behavior, sleep/resume, tray interaction, keyboard focus, and the real Notepad launch. No automated `[Hardware]` test is registered in Phase 1. Document device topology and whether a VM, RDP, KVM, or vendor remapper was present.

## Test data rules

- Recorded input vectors contain physical metadata only, never captured text or real typing sessions.
- Device paths and serials in fixtures are synthetic.
- Logs and snapshots must use deterministic fake paths/SIDs and contain no secrets.
- Do not commit SQLite databases, runtime logs, crash dumps, or a developer's device inventory.
- A malformed input fixture should name the invariant it violates and the expected safe failure.

## Phase 1 verification matrix

| Behavior | Unit | Integration | Manual hardware |
|---|:---:|:---:|:---:|
| key normalization and numpad distinction | yes | recorded vector | confirm display |
| selected-device filtering | yes | fake source | two physical keyboards |
| repeat suppression | yes | fake launcher | hold Numpad 1 |
| Enabled/Disabled and emergency toggle | yes | Agent contract | tray/chord |
| binding persistence | yes | SQLite restart | restart App/Agent |
| actual Notepad launch | no | fake launcher | yes |
| no foreground-key suppression | no | no | observe Phase 1 limitation |
| current-user IPC boundary | protocol/options | same-user success | cross-SID denial not run |

## Regression expectations

A failure to enumerate hardware must not erase stored bindings. A malformed binding row is rejected rather than activated; Phase 1 reports the error but does not implement a quarantine store. A full input boundary drops/rejects according to policy and exposes an aggregate diagnostic counter. The hardware-visible counter and sleep/resume behavior remain manual checks. Tests should assert behavior and state, not timing sleeps, except for bounded process-integration timeouts.
