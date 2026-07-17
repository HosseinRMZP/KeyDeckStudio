# Architecture

## Scope

This architecture supports the Phase 1 vertical slice while leaving explicit seams for later phases. Only Phase 0/1 behavior is implemented now. Future project names and contracts do not imply that future capabilities exist.

## Process topology

```text
┌──────────────────────────┐     current-user, session-named IPC    ┌──────────────────────────┐
│ KeyDeckStudio.App (WPF)  │ <──────────────────────────────────> │ KeyDeckStudio.Agent      │
│ editor and diagnostics   │                                      │ tray, input, execution   │
└──────────────────────────┘                                      └─────────────┬────────────┘
                                                                                │
                                                  ┌─────────────────────────────┼──────────────┐
                                                  │ Raw Input message window    │ local store  │
                                                  │ bounded execution pipeline │ process API  │
                                                  └─────────────────────────────┴──────────────┘
```

Both processes run unelevated in the interactive user's session. The Agent is not a Windows Service: input, tray, overlay, audio, and desktop operations belong to that session. Closing the WPF window does not implicitly grant permission to terminate the Agent.

## Logical projects and dependency direction

- `KeyDeckStudio.Core`: domain types, device/trigger/binding/action definitions, validation, state transitions; no WPF, EF Core, or Win32.
- `KeyDeckStudio.Application`: use cases and ports for input, persistence, action execution, and diagnostics.
- `KeyDeckStudio.Contracts`: versioned App-Agent messages, framing/JSON validation, and session-derived instance names.
- `KeyDeckStudio.Windows`: Raw Input, device enumeration, normalization, and constrained process launch.
- `KeyDeckStudio.Infrastructure`: local persistence and logging adapters.
- `KeyDeckStudio.Agent`: composition root for background capture, tray/state, and action execution.
- `KeyDeckStudio.App`: WPF/MVVM composition root for device selection, binding capture, and diagnostics.

Later projects such as OBS, Overlay, Packaging, and Community API remain out of Phase 1. Core depends on nothing platform-specific; Application depends on Core; adapters depend inward; composition roots select adapters.

## Input pipeline

```text
WM_INPUT / WM_INPUT_DEVICE_CHANGE
  -> RawInput reader, parser, and device-handle map
  -> NormalizedKeyEvent
  -> bounded Agent input channel (non-blocking callback write)
  -> KeyEventProcessor
       (emergency/capture/mode/device/repeat/exact-binding gates)
  -> SQLite binding repository
  -> allowlisted Notepad process launcher
  -> typed ActionExecutionResult / current diagnostics
```

The hidden/message-only window registers `RIDEV_INPUTSINK` and `RIDEV_DEVNOTIFY`. Its callback copies/normalizes required metadata, attempts a non-blocking bounded enqueue, records an aggregate overflow counter when full, and returns. It never queries the database, writes a file, sends IPC, starts a process, or waits on asynchronous work.

`NormalizedKeyEvent` contains stable-device identity after handle resolution, scan code, virtual key, extended flag, key up/down, repeat classification, modifiers, and relevant lock state. It deliberately contains no runtime handle, character translation, or typed text.

## Device identity

Runtime Raw Input handles are connection-scoped. Phase 1 hashes VID/PID plus an available hardware serial; if there is no reliable serial, it falls back to VID/PID plus the normalized interface path. Only the resulting identifier is persisted in the selection/binding. Full interface paths are not emitted in normal logs. A dedicated nickname/pairing flow and ambiguity warning for serial-less devices are deferred; their path-backed identities can change after a USB-port move.

## Input modes

Phase 1 enables only `NonExclusivePerDevice`. Raw Input provides source-device attribution; the evaluator compares that identity with the binding. It cannot prevent delivery to the foreground application.

`GlobalExclusiveByKey` (a future low-level hook, blocking the chosen key on every keyboard) and `PerDeviceExclusiveDriver` (a future signed KMDF filter) remain disabled design concepts. Raw Input and a low-level hook are not correlated and advertised as reliable per-device suppression. No Driver artifact is generated or installed.

## State and trigger semantics

The operational state gate rejects binding actions unless state is Enabled. Device arrival/removal, capture needed by the foreground editor, and the emergency chord remain narrowly processed while Disabled. The fixed emergency chord is edge-triggered:

```text
Enabled --chord--> Disabled
Paused  --chord--> Disabled
Disabled --chord--> Enabled
```

The detector accepts only a non-repeat F12 key-down with exactly Ctrl, Alt, and Shift. Raw Input repeat classification suppresses repeated F12 key-downs until F12 is released; the other modifiers need not all be released before a later F12 press. The shortcut is accepted from any one keyboard and is not consumed in `NonExclusivePerDevice` mode.

The Phase 1 binding fires on the first matching Numpad 1 key-down and ignores subsequent repeat key-down messages until Windows reports a key-up. A binding key includes stable device identity plus physical key fields, not display name alone. General completed-press and hold evaluators are deferred.

## Execution and concurrency

Phase 1 stores one versioned relational binding definition and supports only the Notepad launch slice. The launcher checks cancellation before start, allowlists `notepad.exe`, resolves the absolute System32 path, rejects arguments, and uses no shell. A general action registry, permissions, timeouts, process-lifetime cancellation, and per-binding execution policies are later-phase design.

Phase 1 consumes the bounded input queue sequentially, so one binding execution cannot overlap itself. Rich per-binding execution policies belong to Phase 2. Queue capacities and overflow outcomes have safe finite defaults. Failures become typed results and diagnostics; they do not terminate the input loop.

## IPC

App-Agent communication uses a versioned local Named Pipe protocol. The server and client use the .NET `CurrentUserOnly` option, the server caps frame length at 64 KiB, every DTO is validated, and responses must echo the request identifier. This is an OS current-user boundary, not authentication between mutually distrusting applications running as the same user. UI text is never trusted as an action command. See ADR 0006.

Connection loss is normal: each App request has a four-second timeout, startup retries use a fixed 250-ms interval, and snapshot polling uses a fixed 750-ms interval. The Agent continues with its last committed configuration. `CurrentUserOnly` enforces the Windows-user boundary; the session ID in the pipe name isolates ordinary per-session instances but is not connected-client session authorization. Explicit remote/cross-session denial was not tested. Repository integration tests add an unguessable instance suffix so they cannot attach to a normal Agent. Only one Agent owns the per-session input/persistence writer lease.

## Persistence

SQLite through EF Core is the local durable store. Phase 1 keeps the selected-device setting and the exact Notepad binding in relational rows; no general action-graph JSON loader is enabled. Writes are transactional and loaded rows are validated before activation. Schema migrations live in the repository.

The data root resolves in this order:

1. non-empty `KEYDECKSTUDIO_DATA_ROOT`, intended for tests and explicit diagnostics;
2. `%LOCALAPPDATA%\KeyDeckStudio` for production.

Relative override paths are rejected before any directory is created; absolute overrides are canonicalized. Production never silently writes into the repository. Verification uses `.artifacts/manual-data`, which is disposable and must not be committed. See ADR 0007.

## Observability and failure behavior

Structured JSON logs have bounded rolling retention and stable event IDs. Release logging does not trace every key. Normal logs exclude device paths, typed text, and raw key history, and common secret-bearing values are redacted. Diagnostics expose current/last state rather than an event stream. Malformed IPC and invalid persisted binding rows are rejected with a bounded error while the Agent request/input loops remain alive.
