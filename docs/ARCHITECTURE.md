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
- `KeyDeckStudio.Infrastructure`: local persistence, strict embedded keyboard layouts, and logging adapters.
- `KeyDeckStudio.Agent`: composition root for background capture, tray/state, and action execution.
- `KeyDeckStudio.App`: WPF/MVVM composition root for device selection, binding capture, and diagnostics.

Later projects such as OBS, Overlay, Packaging, and Community API remain out of Phase 1. Core depends on nothing platform-specific; Application depends on Core; adapters depend inward; composition roots select adapters.

The inert `KeyDeckStudio.Identity` contract project is present but is not
referenced by the App or Agent. It depends inward only on `KeyDeckStudio.Core`
to reuse the disabled future media taxonomy. The separate
`KeyDeckStudio.Community.Api` Phase 2D executable currently maps only generic
liveness and fail-closed readiness while every Identity capability is disabled;
the App and Agent neither reference nor start it. The separate
`KeyDeckStudio.Community.Persistence` library contains only a reviewed
five-table EF relational model plus a pinned Npgsql provider and offline
generated PostgreSQL initial migration. Its design-time factory has no
connection string, and no connection, repository implementation, migration
execution or runtime registration exists.
The API assembly also contains an unregistered strict deployment-intent parser
that permits only exact PostgreSQL intent, an opaque protected connection
reference and conservative timeout/pool bounds; it cannot resolve that
reference or claim readiness.
An unregistered protected-reference seam adds hard timeout/cancellation and an
owned zeroing byte buffer. Its only production implementation returns
unavailable, so no deployment secret is currently read.
An unregistered API factory accepts only that owned secret plus strict
deployment intent and constructs a hardened but unopened Npgsql data source.
It rejects local/IP/multi-host targets and unreviewed connection options,
enforces full TLS hostname validation and bounded timeouts/pooling, and keeps
provider-owned secret lifetime inside an async-disposable handle. No production
composition path calls the factory.
The persistence assembly also contains one narrow create-or-link EF adapter.
It uses the existing Identity command/result contracts and a serializable
transaction but deliberately does not implement the complete repository port.
It is tested through the relational model and remains unregistered.
The complete `IIdentityRepositoryReader` port has a separate unregistered EF
adapter using exact no-tracking lookups and capped, revalidated session/token
snapshots. A shared internal mapper validates database rows before they cross
back into Identity contracts.
A second narrow serializable adapter implements unlink only. It reuses the
existing pure policy and commits an exact tracked removal only after ownership,
recent-authentication and final-identity checks pass. It is also unregistered.
A third narrow serializable adapter rotates hashed refresh-token metadata. It
delegates decisions to the pure transition and commits the current revision and
pre-hashed successor together; it never generates or receives plaintext tokens.
An unregistered authorization-code consumer similarly uses an exact hashed
lookup and serializable transaction, writing only the pure transition's single
successful consume timestamp and revision.
The unregistered family-revocation adapter caps tracked session/token
snapshots, applies the pure transition and commits only changed revocation
timestamps plus optimistic revisions in one serializable transaction.
The narrow single-session logout adapter composes those same pure transitions
inside one serializable context so the exact session and complete bounded
family commit or roll back together.
The narrow account-wide logout adapter caps the account at 64 sessions and 128
tokens per family, then advances security state and revokes every family in one
serializable transaction.
One unregistered persistence composition implements the complete existing
`IIdentityWorkflowRepository` by delegating to these reviewed adapters over a
shared context factory. It adds no behavior and is not registered by the API.
An unregistered API-side lifetime then binds that repository to the hardened
unopened Npgsql handle. It blocks context creation after disposal and releases
provider-owned secret state exactly once; production composition still omits it.
Other future logical
boundaries are `.Community`, `.Media`, `.CameraEffects`, `.Moderation`,
`.Storage`, and `.BackgroundJobs`, with a separate
`KeyDeckStudio.Media.Worker` deployable. Those remain documented only.
Community services never run inside the input callback, Agent, or WPF UI
process.

The Core future-contract namespace distinguishes `AutomationProfile` from
`CreatorProfile`, defines stable media/collection states and records all future
feature defaults as disabled. The Application camera interfaces are inert
provider seams; no provider is registered. These additive contracts do not
change current persistence or App-Agent wire formats.

The staged Phase 2C display boundary uses immutable bounded monitor snapshots
with physical-pixel virtual-desktop geometry and opaque hash-derived monitor
IDs. Exact targets stop when absent and never fall back to the primary display.
`IDisplayMonitorDiscovery` remains an unregistered Application port, while
`MultiMonitorAutomationEnabled` defaults false. No raw monitor device path is
persisted or emitted through ordinary diagnostics.

The first Windows adapter enumerates fresh active topology through bounded
Win32 calls, correlates current GDI display names with monitor interfaces and
hashes normalized interface identity before constructing Core descriptors.
Native handles and raw interface strings stay inside the adapter. It remains
unregistered and performs no window operation.

Future window placement first passes through exact launched-process selection:
the launch operation ID, PID and UTC process start instant must match exactly.
Only one visible, unowned, non-tool and non-cloaked top-level candidate is
eligible. Candidates expose no title text, and zero or multiple matches fail
closed before placement.

The unregistered Windows discovery adapter polls bounded `EnumWindows`
snapshots without reading captions, rechecks process start time to reject PID
reuse, and maps the selected native handle to one random per-discovery token.
Its synchronized registry holds at most four independent 30-second leases.
Each token is one-use, replay-resistant and pruned on access; a fifth lease
evicts only the oldest, while failed discovery preserves unrelated leases.
`HWND` never enters Core, persistence or IPC.

Placement intent is validated before a platform call against the exact monitor
snapshot timestamp the user reviewed. Exact monitor resolution has no primary
fallback, and custom physical-pixel rectangles must remain wholly inside the
current working area. Stale topology, missing hardware and escaped bounds are
separate closed outcomes.

The unregistered Windows placement adapter shares discovery's bounded
ephemeral token registry. After fresh validation it consumes one exact token, rechecks
the native window, moves with no-activate/no-z-order flags and maximizes only
after successful movement. Production construction reads the false
`MultiMonitorAutomation` gate; native handles and failure details remain local.

The inert multi-monitor browser plan binds one through four distinct exact
monitor targets to normalized credential-free `HTTPS` destinations and a
closed sequential/parallel policy. It records the exact reviewed topology
timestamp; changed topology or a missing monitor fails closed. This Core
snapshot has no browser launcher, persistence, runtime registration or enabled
feature.

Its pure safe-preview projection revalidates that topology before returning any
rows. A complete preview exposes only ordered alias/friendly-name, normalized
destination and closed ordering policy; it never includes raw display names,
window titles, handles or executable paths. Failure returns no partial rows.

The disabled browser-launch port accepts one exact reviewed plan/step identity,
an opaque browser application reference, a separately normalized destination,
mandatory new-window semantics and a bounded timeout. Success must return a
PID-reuse-resistant process receipt; closed failures expose no path, argument
string or native details. No platform implementation is registered.

The production-disabled single-step coordinator composes monitor discovery,
browser launch, exact-window discovery and placement only through Application
ports. Before launch and again before placement it compares exact IDs, bounds,
working areas, DPI and primary state with the reviewed topology; capture time
and user-facing labels are intentionally not topology identity. Every closed
failure stops later stages, and tests use only fakes.

The unregistered Windows browser launcher resolves an opaque Application
resource, revalidates a local executable and admits only Chrome, Edge or
Firefox executable names. It passes `--new-window` and the normalized
destination as separate argument-list items with shell execution disabled.
Resource resolution is timeout-bounded and only an exact PID/start-time receipt
is returned. Its public construction remains false-gated; tests launch nothing.

The complete-plan coordinator requires one unique caller-owned launch and
placement operation pair per reviewed step. Sequential policy preserves order
and stops before later work after a failure. Parallel policy starts at most four
reviewed steps, signals linked cancellation after the first failure, observes
all tasks and returns results in reviewed order. Its public constructor is
false-gated and no runtime composition exists.

An explicit repository-local Phase 2C verifier is the only enabled composition
of these seams. It is not referenced by App/Agent, prints a safe in-memory
preview by default and requires a distinct execution switch before any browser
launch. It persists nothing, admits at most four current monitors and keeps
normal production feature defaults false.

Core also contains the local `AutomationProfile`/`AutomationLayer` model from
ADRs 0048-0049. SQLite owns the selected profile, active layer and binding
ownership; IPC v9 exposes bounded revision-checked mutations; the Agent is the
only runtime writer and invalidates the action-queue generation on selection
changes. The bilingual App controls call that Agent boundary and never write
the database directly. This remains local Phase 1 configuration and is not an
account, Community or cloud-sync feature.

## Input pipeline

```text
WM_INPUT / WM_INPUT_DEVICE_CHANGE
  -> RawInput reader, parser, and device-handle map
  -> NormalizedKeyEvent
  -> bounded Agent input channel (non-blocking callback write)
  -> KeyEventProcessor
       (emergency/capture/mode/device/repeat/exact-binding gates)
  -> SQLite binding repository
  -> bounded action channel (non-blocking scheduler write)
  -> sequential cancellable action worker
  -> reviewed application/audio/text/website/sequence launcher
  -> typed ActionExecutionResult / current diagnostics
```

The hidden/message-only window registers `RIDEV_INPUTSINK` and `RIDEV_DEVNOTIFY`. Its callback copies/normalizes required metadata, attempts a non-blocking bounded enqueue, records an aggregate overflow counter when full, and returns. It never queries the database, writes a file, sends IPC, starts a process, or waits on asynchronous work.

`NormalizedKeyEvent` contains stable-device identity after handle resolution, scan code, virtual key, extended flag, key up/down, repeat classification, modifiers, and relevant lock state. It deliberately contains no runtime handle, character translation, or typed text.

## Device identity

Runtime Raw Input handles are connection-scoped. The adapter resolves the Windows device
container for each interface and groups only interfaces that share the same non-empty
container ID. Every member handle routes to one representative persisted identity; a prior
selected identity is preferred to preserve bindings. Two equal VID/PID models with different
containers remain separate, and unresolved containers fail closed to separate rows.

The representative identity hashes VID/PID plus an available hardware serial; if there is no
reliable serial, it falls back to VID/PID plus the normalized interface path. Full paths and
container IDs are not emitted in normal logs. Users can persist a nickname and validated
visual layout; path-backed identities can still change after a USB-port move.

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

The visual binding fires on the configured Down or Up transition and ignores repeat key-down messages. Physical execution identity is stable device ID plus scan code and extended flag; captured virtual-key/modifier values remain metadata because Num Lock can change them for the same numpad key. General completed-press and hold evaluators are deferred.

## Execution and concurrency

The development build submits reviewed actions to a capacity-64 action channel after binding
evaluation. One worker executes them sequentially, so slow audio or sequence steps cannot
block input evaluation. A full queue rejects the new action and increments a diagnostic
counter. Paused or Disabled cancels the active action and invalidates pending actions.

The launcher checks cancellation, uses typed actions without a shell, and executes bounded
flat sequences in order. Delay steps are cancellable. Rich per-binding execution policies,
general permissions, process-lifetime cancellation, and parallel graphs remain later work.
Failures become typed results and do not terminate either background loop.

A website action is a separate reviewed leaf action. Core accepts only a bounded absolute
`HTTPS` URI with a valid host and no embedded credentials. The Agent validates it again at
the IPC and persistence boundaries; the Windows adapter delegates the normalized URI to the
user's default browser. The App and Agent perform no HTTP request, DNS resolution, redirect
handling, or download for this action. See ADR 0047.

## IPC

App-Agent communication uses a versioned local Named Pipe protocol. The server and client use the .NET `CurrentUserOnly` option, the server caps frame length at 64 KiB, every DTO is validated, and responses must echo the request identifier. This is an OS current-user boundary, not authentication between mutually distrusting applications running as the same user. UI text is never trusted as an action command. See ADR 0006.

Connection loss is normal: interactive App requests have a four-second timeout, while snapshot probes use a 750-ms cap so cold start and reconnect cannot accumulate long foreground waits. Initialization performs one bounded probe, optionally starts the colocated Agent, and then leaves recovery to background polling. Snapshot polling accelerates to 90 ms while a device or capture is active and backs off to 750 ms while idle. The Agent continues with its last committed configuration. `CurrentUserOnly` enforces the Windows-user boundary; the session ID in the pipe name isolates ordinary per-session instances but is not connected-client session authorization. Explicit remote/cross-session denial was not tested. Repository integration tests add an unguessable instance suffix so they cannot attach to a normal Agent. Only one Agent owns the per-session input/persistence writer lease.

## Persistence

SQLite through EF Core is the local durable store. Selected-device settings and typed
bindings use relational rows; a flat sequence is encoded as bounded versioned metadata in
the existing action column. Reviewed website actions use a distinct `website-v1:` prefix in
that same bounded column. Both are validated again on load. No general action-graph loader is
enabled. Writes are transactional and schema migrations live in the repository.

The data root resolves in this order:

1. non-empty `KEYDECKSTUDIO_DATA_ROOT`, intended for tests and explicit diagnostics;
2. `%LOCALAPPDATA%\KeyDeckStudio` for production.

Relative override paths are rejected before any directory is created; absolute overrides are canonicalized. Production never silently writes into the repository. Verification uses `.artifacts/manual-data`, which is disposable and must not be committed. See ADR 0007.

## Observability and failure behavior

Structured JSON logs have bounded rolling retention and stable event IDs. Release logging does not trace every key. Normal logs exclude device paths, typed text, and raw key history, and common secret-bearing values are redacted. Diagnostics expose current/last state rather than an event stream. Malformed IPC and invalid persisted binding rows are rejected with a bounded error while the Agent request/input loops remain alive.

## Future cloud and media topology

```text
Desktop public client -> HTTPS Community API -> PostgreSQL metadata
                                  |           -> Identity/session store
                                  +-> signed URL -> quarantine object storage
                                                       |
                                                Media Worker
                                         scan/decode/transcode/moderate
                                                       |
                                             approved object delivery
```

Desktop authentication uses the system browser and a one-time Backend code with
PKCE. The Backend, not Google or the Desktop, owns KeyDeck sessions. Media bytes
bypass PostgreSQL and cannot become public until quarantine processing and
moderation succeed. Cloud sync converts machine-local targets into unresolved,
disabled references. Detailed boundaries live in the new Community documents
and ADRs 0012-0018.
