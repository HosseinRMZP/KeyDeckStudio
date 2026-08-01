# KeyDeck Studio progress

Last updated: 2026-08-01

This is a stable Phase 0 / Phase 1 baseline with reviewed website-action and
local Profile/Layer extensions, completed production-disabled Phase 2A-2C
boundaries, and a health-only disabled Phase 2D server foundation. No Driver is
present, and the App and Agent do not require elevation.

## Completed

- The accepted local product is republished as a compact x64 portable bundle.
  `Publish-Phase1.ps1` now atomically replaces the publish directory, includes
  the current Persian quick-start as `README-FA.md`, and recreates the ZIP on
  every run. The final archive contains 105 entries, is 27,795,725 bytes and
  has SHA-256
  `61FB69F0D2A33E81D8FFD8112D19334DF5C40808F6F492E5DA65221B24FE9CE6`.
  A repository-local isolated smoke launch proved that the packaged App starts
  its colocated packaged Agent; both exact test processes were then stopped.
- Quick Setup now offers an explicit session-only complete key override. When
  enabled, active assigned scan codes are suppressed globally through a bounded
  low-level Windows hook. Because suppressed transitions are not redelivered by
  Raw Input, the bounded callback queues only their key identity/transition for
  a background Agent service, which reuses the existing bounded action queue.
  The option is off after every Agent restart, fails open, never
  blocks F12, turns off on pause/disable or the emergency chord, ignores
  injected input and honestly affects the same key on every
  keyboard. Protocol v12 is isolated on `Agent.v12`; no Driver, elevation,
  generated input or persistent Windows remap was added. Automated verification
  covers hook policy, bounded overflow, Agent synchronization, IPC and UI state:
  focused Windows passes 117/117, Application 180/180, Agent 37/37 and UI
  command state 17/17. The first real-keyboard check proved that Windows does
  not redeliver suppressed input through Raw Input, so the option was turned
  off and the direct bounded hook-to-action path was added. The complete
  solution passes 2216 tests with 3 explicit external cases skipped. The final
  real-keyboard acceptance passed on 2026-08-01: physical Numpad 1 opened
  Notepad through the direct bounded path while the focused Quick Setup field
  remained empty. The override was then turned off to restore normal behavior.
- Newly authored Quick Setup Notepad-text requests now persist one separately
  typed `WriteNotepadTextAction` instead of depending on a foreground sequence.
  Local IPC v11 carries the exact bounded text on an isolated `Agent.v11` pipe,
  SQLite uses an additive `notepad-text-v1:` payload and older bindings remain
  readable. The Windows boundary starts only built-in argument-free Notepad,
  requires the window and writable UI Automation control to belong to that
  exact new process, applies a five-second outer bound and terminates only its
  owned process on cancellation or failure. It cannot target an existing or
  arbitrary application and cannot be nested in a sequence. Focused suites pass
  14/14 Core, 67/67 parser/protocol, 27/27 Agent, 30/30 Windows and 38/38 related
  Integration tests. Complete related suites pass Core 141/141, Application
  178/178, Windows 109/109 and Agent 34/34; the full x64 Integration suite
  passes 1039 tests with 3 explicit external cases skipped. Release Build exits
  0 with 0 errors and 13 known `NU1900` warnings. Real target/focus independence
  still requires one manual selected-keyboard acceptance check.
- Quick Setup now recognizes the exact Persian/English request to open Notepad
  and then type explicit reviewed text. It previews and persists exactly three
  existing Phase 1 steps: argument-free Notepad, a fixed 750 ms delay and one
  final text action. Core and IPC permit late text only for that exact shape;
  every other late-text target/order remains rejected, and the preview warns
  users not to change focus. Focused Core tests pass 9/9, parser/protocol tests
  pass 65/65, Agent handler tests pass 26/26, related App tests pass 16/16, the
  full x64 Integration suite passes 1038 tests with 3 explicit external cases
  skipped, and Release Build exits 0 with 0 errors and 14 known `NU1900`
  warnings. The real selected-keyboard Notepad focus/timing check passed on
  2026-08-01; ADR 0224 supersedes this shape only for newly authored requests.
- The App now opens directly on Quick Setup and presents one localized
  readiness summary derived from existing state: Agent unavailable, no device,
  selection pending, choose device, ready to listen, capture active or target
  selected. It performs no hidden selection, capture or save. The existing
  process smoke verifies Quick Setup before explicitly navigating to Keyboard
  Designer. Focused WPF binding passes 1/1, readiness/command-state tests pass
  15/15, the full x64 Integration suite passes 1037 tests with 3 explicit
  external cases skipped, and Release Build exits 0 with 0 errors and 13 known
  `NU1900` warnings.
- Quick Setup now contains the shared physical-keyboard selector, bounded
  refresh command, Agent-confirmation status and key-capture command. A new
  user can select the device, wait for confirmed ownership, capture the target
  key, review a request and save it without leaving the page. Pending, failed
  or disconnected selection still blocks capture through the existing command
  policy; no discovery or selection state was duplicated. The focused WPF
  binding test passes 1/1, related command-state tests pass 14/14, the full x64
  Integration suite passes 1036 tests with 3 explicit external cases skipped,
  and Release Build exits 0 with 0 errors and 13 known `NU1900` warnings.
- Quick Setup now recognizes one explicit Persian or English website request,
  previews only its normalized credential-free HTTPS address and saves it to
  the selected physical key through the existing `SaveWebsiteBinding` path.
  HTTP, credentials, malformed addresses and multiple URL tokens fail closed;
  the parser performs no search or network request and never invents a
  destination. Focused parser tests pass 18/18, related Designer tests pass
  14/14, the full x64 Integration suite passes 1036 tests with 3 explicit
  external cases skipped, and Release Build exits 0 with 0 errors and 14 known
  `NU1900` warnings.
- The existing safe local authoring loop is now presented as Quick Setup. A
  user can start the real bounded key capture beside the live selected-key
  status, press the target physical key, describe a supported Persian or
  English result, review the deterministic proposal and save it without
  leaving the page. This reuses the existing allowlisted Phase 1 handlers and
  adds no generated code, arbitrary computer control, Phase 2 gate, Driver,
  protocol or persistence change. The focused WPF binding/localization test
  passes 1/1, the full x64 Integration suite passes 1035 tests with 3 explicit
  external cases skipped, and Release Build exits 0 with 0 errors and 14 known
  `NU1900` warnings.
- Media Library and playlist items can now be assigned to the physical key
  already selected in Keyboard Designer. Both controls submit the strict v10
  `SaveControlledMediaBinding` request, persist only the opaque reference and
  show the saved binding as controlled media with playback explicitly pending.
  No resolved path enters the App or IPC and no disabled playback is presented
  as working. Focused Media Library tests pass 6/6, Designer command-state
  tests pass 13/13, the full normal Integration suite passes 1035 tests with 3
  explicit external cases skipped, and Release Build exits 0 with 0 errors and
  14 known `NU1900` warnings.
- Controlled local-media bindings now have a strict versioned contract across
  IPC, snapshots and SQLite. Protocol v10 adds one `ControlledMedia` shape
  containing an exact `aud_`/`vid_` reference plus matching kind; persistence
  stores only `media-v1:{kind}:{reference}` and still reads legacy path-based
  audio bindings unchanged. No production playback or App assignment control
  is activated. Pipe tests pass 41/41, SQLite binding tests pass 21/21,
  Application passes 165/165, Agent passes 32/32, and the full normal
  Integration suite passes 1033 tests with 3 explicit external cases skipped.
  Release Build exits 0 with 0 errors and 13 known `NU1900` warnings.
- A controlled-reference audio action now complements controlled video without
  reusing the legacy filesystem-path action. It accepts only exact `aud_`
  references, remains behind the disabled local-media feature gate, resolves
  and revalidates the asset at execution time, and never stores a resolved
  path. Focused launcher tests pass 26/26, the complete Windows suite passes
  105/105, the full normal Integration suite remains 1031 passing with 3
  explicit external cases skipped, and Release Build exits 0 with 0 errors and
  14 known `NU1900` warnings.
- The persisted playlist editor now displays ordered items with resolved local
  media names and supports exact-revision rename, remove, move up/down and
  deletion. Deletion uses one atomic revision predicate, so a stale App view
  cannot erase a newer playlist. Focused editor/persistence tests pass 12/12,
  the full normal Integration suite passes 1031 tests with 3 explicit external
  cases skipped, and Release Build exits 0 with 0 errors and 14 known `NU1900`
  warnings. Key assignment remains deferred because the current audio action
  accepts a filesystem path rather than the controlled catalog reference.
- The Media Library now restores up to 1,000 validated audio and video assets
  from the controlled catalogs after restart, ordered newest-first, and skips
  corrupt or inaccessible entries. Users can create persisted mixed playlists
  and add the selected media item through the existing revisioned SQLite
  aggregate. Playlist listing is bounded to 256 validated records and startup
  remains safe before the Agent-owned database schema exists. Focused media
  tests pass 23/23, all 14 App/Agent handshake tests pass, the full normal
  Integration suite passes 1029 tests with 3 explicit external cases skipped,
  and Release Build exits 0 with 0 errors and 14 known `NU1900` warnings.
- The desktop shell now contains real Media Library, Account and Settings
  navigation. Media Library imports WAV/MP3/WMA sounds and MP4/WebM video memes
  through the existing bounded, signature-checking, hash-validating controlled
  catalogs and displays only committed metadata without the selected source
  path. Account honestly reports Guest Mode while online sign-in and profile
  upload remain unavailable; Settings exposes the working language switch and
  input-safety policy. Two focused import-projection tests and localization
  parity pass. The full normal Integration suite passes 1023 tests with 3
  explicit external cases skipped. Release Build exits 0 with 0 errors and 13
  known `NU1900` warnings.
- A fresh user-deliverable Phase 1 x64 bundle was published on 2026-07-30.
  The reproducible output contains 58 top-level files, including the colocated
  App and Agent executables and both .NET 10 runtime manifests. A compressed
  handoff archive is available under repository-local ignored artifacts, and a
  Persian quick-start now explains one-click launch, local data location,
  runtime prerequisite, the non-exclusive input limitation and the
  intentionally disabled online foundation. Publishing exited 0; no Driver,
  certificate, elevation, route or online runtime was added.
- Runtime shutdown now emits exactly one value-free observation across repeated
  stop and disposal: completed is `Accepted`, bounded drain timeout is
  `TimedOut`, observation cancellation is `Cancelled` and an escaping failure
  is `Failed`. Audit availability cannot alter the original result or abandon
  retained disposal. The focused lifetime suite passes 39/39 and a broader
  related runtime/audit suite passes 157/157. After an initial run lacked the
  required App/Agent/API build outputs, Release Build succeeded with 0 errors
  and 14 known `NU1900` warnings; the full normal Integration rerun passes 1021
  tests with 3 explicit external cases skipped. Cumulative normal passing tests
  are 2147.
- Callback completion now maps only its generic status to value-free audit:
  `Completed` is `Accepted`, generic failure is `Rejected`, cancellation is
  `Cancelled` and escaping exceptions are `Failed`. The focused lifetime suite
  passes 36/36 and the related runtime suite passes 121/121. After one
  unrelated transient video-catalog failure passed both isolated and full
  reruns, the full normal Integration suite passes 1018 tests with 3 explicit
  external cases skipped; cumulative normal passing tests are 2144. Release
  Build exits 0 with 0 errors and 26 known `NU1900` warnings.
- Authorization preparation now emits value-free `Accepted`, `Rejected`,
  `Cancelled` or `Failed` observations after its owned transition. Unavailable
  delivery cannot discard the prepared result or replace its original outcome.
  The focused lifetime suite passes 34/34 and the related runtime suite passes
  119/119. The full normal Integration suite passes 1016 tests with 3 explicit
  external cases skipped; cumulative normal passing tests are 2142. Release
  Build exits 0 with 0 errors and 26 known `NU1900` warnings.
- The readiness-gated Google host now observes every post-readiness startup
  outcome with a value-free `RuntimeStartup` event: closed is `Rejected`,
  cancellation is `Cancelled` and other exceptions are `Failed`. Observation
  occurs after owned cleanup and unavailable delivery cannot replace the
  original result or exception. The focused lifetime suite passes 31/31 and
  the related runtime suite passes 116/116. The full normal Integration suite
  passes 1013 tests with 3 explicit external cases skipped; cumulative normal
  passing tests are 2139. Release Build exits 0 with 0 errors and 26 known
  `NU1900` audit-endpoint warnings. No production audit sink was registered.
- The readiness-gated Google host now requires a delivered value-free
  `RuntimeStartup`/`Accepted` event after successful owned construction.
  Unavailable delivery closes the gate, disposes both constructed handlers
  exactly once and returns only the generic closed result. The focused
  lifetime suite passes 28/28 and the related runtime suite passes 113/113.
  The full normal Integration suite passes 1010 tests with 3 explicit external
  cases skipped; cumulative normal passing tests are 2136. Release Build exits
  0 with 0 errors and 27 known `NU1900` audit-endpoint warnings. No production
  audit sink was registered.
- The readiness-gated Google host now requires successful delivery of one
  value-free accepted-readiness audit event immediately before runtime
  construction. Unavailable audit closes the host without invoking either
  handler factory method. The focused lifetime suite passes 27/27 and the
  related runtime suite passes 112/112. The full normal Integration suite
  passes 1009 tests with 3 explicit external cases skipped; cumulative normal
  passing tests are 2135. Release Build exits 0 with 0 errors and 26 known
  `NU1900` audit-endpoint warnings. No audit sink was registered.
- The internal Google runtime minimal-audit envelope now contains exactly
  version, normalized category/outcome and UTC occurrence time, with no
  identifier or correlation. Its unregistered writer validates five-minute
  freshness, bounds sink observation to 500 ms, never retries or buffers and
  maps failures to one unavailable result. The focused suite passes 13/13 and
  the related runtime suite passes 110/110. The full normal Integration suite
  passes 1007 tests with 3 explicit external cases skipped; cumulative normal
  passing tests are 2133. Release Build exits 0 with 0 errors and 26 known
  `NU1900` audit-endpoint warnings. No audit sink was added.
- The final internal Google host owner now gates its one startup attempt on
  exact fresh four-reference readiness. Blocked/failed evidence closes the host
  before handler creation, concurrent starts share one evidence read and stop
  racing a delayed read prevents later startup. The focused lifetime suite
  passes 25/25 and the related runtime suite passes 97/97. The full normal
  Integration suite passes 994 tests with 3 explicit external cases skipped;
  cumulative normal passing tests are 2120. Release Build exits 0 with 0 errors
  and 26 known `NU1900` audit-endpoint warnings. The gate remains unregistered.
- The internal unregistered Google readiness source now resolves all four exact
  activation references concurrently under one bound, validates typed
  provider/signing/refresh payloads, delegates the owned connection only to a
  narrow fake schema-probe port, clears all temporary values and emits only
  short-lived non-secret evidence. Its focused suite passes 13/13 and the
  related runtime suite passes 92/92. The full normal Integration suite passes
  989 tests with 3 explicit external cases skipped; cumulative normal passing
  tests are 2115. Release Build exits 0 with 0 errors and 26 known `NU1900`
  audit-endpoint warnings. No concrete probe or real connection was added.
- The pure internal authenticated Google readiness admission now requires fresh
  positive repository/current-migration evidence bound exactly to the admitted
  provider-registration, PostgreSQL connection, ES256 signing and refresh-HMAC
  references. It cannot create evidence or resolve secrets. The focused
  admission suite passes 28/28 and the related runtime suite passes 79/79. The
  full normal Integration suite passes 976 tests with 3 explicit external
  cases skipped; cumulative normal passing tests are 2102. Release Build exits
  0 with 0 errors and 26 known `NU1900` audit-endpoint warnings. Production
  readiness remains unavailable.
- The unregistered authenticated Google host lifetime now owns fail-closed
  startup and one retained shutdown task. Stop closes admission, observes drain
  for at most 15 seconds and reports a generic timeout without cancelling or
  abandoning final disposal. Observation cancellation also leaves disposal
  owned. The focused lifetime suite passes 20/20 and the related runtime suite
  passes 67/67. The full normal Integration suite passes 964 tests with 3
  explicit external cases skipped; cumulative normal passing tests are 2090.
  Release Build exits 0 with 0 errors and 26 known `NU1900` audit-endpoint
  warnings. No host registration was added.
- The internal authenticated Google runtime lifetime now has an explicit
  idempotent shutdown-admission transition. Shutdown rejects new startup,
  preparation and callback work before waiting for an already active operation,
  then disposal drains and releases the owned composition exactly once. The
  focused lifetime suite passes 15/15 and the related runtime suite passes
  62/62. The full normal Integration suite passes 959 tests with 3 explicit
  external cases skipped; cumulative normal passing tests are 2085. Release
  Build exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings.
  Host registration and its maximum drain time remain unselected.
- The internal unregistered fixed-endpoint Google handler factory now creates
  distinct token and JWKS handlers with exact direct-connect, TLS,
  certificate-revocation, pooling, timeout, header and drain bounds. Four
  fake-only focused tests and the 60-test related runtime suite pass. The full
  normal Integration suite passes 957 tests with 3 explicit external cases
  skipped; cumulative normal passing tests are 2083. Release Build exits 0
  with 0 errors and 26 known `NU1900` audit-endpoint warnings. Runtime
  activation remains blocked and no production consumer was added.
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
- Reviewed website bindings accept only normalized credential-free `HTTPS`
  addresses, persist them with a versioned prefix, and delegate them to the
  Windows default browser without an App/Agent HTTP client.
- ADRs 0048-0049 now cover bounded local `AutomationProfile`/`AutomationLayer`
  state end to end: SQLite migration preserves legacy bindings in a default
  layer, protocol v9 uses revision-checked mutations, the Agent owns atomic
  selection/switching and invalidates old queued work, and the App exposes
  working create/rename/delete/activate controls.
- The final real-hardware Profile/Layer check passed on the laptop keyboard:
  physical Numpad 8 opened Notepad in the default layer and inserted the
  reviewed `LAYER B OK` text in the second layer. Restart restored the selected
  profile, active layer, and both isolated bindings; the default layer was
  restored after verification.
- Deterministic Persian/English smart-action proposal parsing. It only proposes
  supported Phase 1 actions for review; it does not generate or execute hidden
  arbitrary code.
- The first Phase 2A Automation Composer slice adds an inert typed proposal
  model, provider-neutral `IAutomationPlanProvider`, an adapter over the existing
  deterministic parser, derived permission requirements, structural validation,
  and explicit missing-information states. Provider output cannot execute or
  persist itself, resource choices remain opaque IDs, and this slice changes no
  UI, SQLite schema, App-Agent protocol, runtime registration, or package.
- The second Phase 2A slice adds a dedicated transient Composer preview view
  model and a localized scrollable Smart Action Lab panel behind the new
  production-disabled `AutomationComposerPreview` gate. It projects only
  validated typed steps, permissions, warnings, confidence and missing data;
  prompt/target changes cancel stale work, provider failures fail closed, and
  no save or execute command exists.
- The third Phase 2A slice separates explicit approval from provider output.
  Exact proposal-ID confirmation creates an immutable approved snapshot that
  omits raw prompt text, provider summary and confidence. A revalidating
  `IAutomationPlanRepository` contract plus pure optimistic transition defines
  create, next revision, exact replay, stale revision and conflicting replay;
  no concrete database or runtime adapter exists yet.
- The fourth Phase 2A slice adds an unregistered SQLite adapter and additive
  migration for approved plans. A bounded version-one JSON payload contains
  only reviewed typed data; relational metadata holds optimistic revision and
  operation identity. Writes are transactional, loaded rows are strictly
  revalidated, malformed/unknown/duplicate JSON fails closed, restart restores
  plans, and legacy Phase 1 bindings survive migration unchanged.
- The fifth Phase 2A slice adds a pure approved-plan compiler that reuses the
  existing `KeyBinding`, allowlisted leaf actions and flat `SequenceAction`.
  Only a physical Press trigger is currently accepted. Application/audio steps
  resolve opaque IDs through `IAutomationResourceResolver` and then pass the
  existing path policies; missing, stale, type-mismatched, unsafe or
  unrepresentable plans fail closed without execution or persistence.
- The first Phase 2B slice adds an unregistered controlled local-audio catalog.
  Explicitly selected local WAV, MP3 and WMA files are bounded to 64 MiB,
  checked against their file signatures, streamed into the configured data root
  while calculating SHA-256, and committed atomically under opaque IDs. Strict
  metadata reload rechecks size and content hash; stale, missing and
  type-mismatched resources fail closed through `IAutomationResourceResolver`.
  Source paths and raw prompts are never persisted, and no UI, IPC or playback
  wiring was added.
- The second Phase 2B slice adds a separate unregistered local-video catalog
  for explicitly selected MP4/WebM files. Imports are bounded to 256 MiB; MP4
  requires an `ftyp` signature and WebM requires EBML plus a bounded `webm`
  marker. Bytes are hash-verified and atomically stored under opaque `vid_`
  IDs. Cancellation, unsupported/mismatched content, oversized sparse files and
  post-import tampering fail closed. No codecs, preview or playback were added.
- The third Phase 2B slice adds an inert, unregistered media-preview preparation
  boundary. It resolves opaque audio/video IDs only through the hash-validating
  catalogs, rebuilds paths beneath the configured data root, and exposes no
  selected source path. A one-active coordinator cancels and supersedes older
  requests, prevents late-result overwrite, propagates caller cancellation and
  fails malformed ready results closed. It does not open, decode or play media.
- The fourth Phase 2B slice extends approved plans with a reviewed video step
  and explicit local-video permission. Compilation validates the opaque `vid_`
  reference but stores no resolved path in `PlayVideoAction`; execution resolves
  and hash-checks it again. A one-active WPF host reports completion, failure,
  close, replacement and cancellation, so sequential execution cannot advance
  after a failed video. The `LocalMediaPlayback` feature defaults to false and
  production uses a rejecting resolver; no App/Agent DI, IPC, persistence or UI
  route can invoke it yet.
- The fifth Phase 2B slice adds a separate bounded media-completion wait without
  changing legacy immediate audio playback. The typed validator permits the
  wait only immediately after audio; the compiler carries the reviewed timeout
  into `WaitForMediaCompletionAction`. The audio host retains the latest
  one-active completion and reports completed, failed, replaced/canceled or
  missing session. Timeout/caller cancellation stops playback, and the existing
  flat sequence stops rather than advancing. The action remains behind the
  default-disabled local-media gate and outside production IPC/persistence/UI.
- The sixth Phase 2B slice adds an inert immutable local-playlist aggregate and
  repository contract. Audio, Video and Mixed lists have bounded names, 100
  ordered items, exact opaque media references, positive revisions and a
  bounded 32-operation replay window. Pure create, rename, append, remove and
  reorder transitions enforce typed content, optimistic conflicts, idempotent
  retry and immutable prior snapshots. No database adapter, playback, DI, IPC
  or UI was added.
- The seventh Phase 2B slice adds an unregistered additive SQLite playlist
  adapter and migration. Strict version-one JSON plus relational schema/revision
  metadata is revalidated on every load; unknown/duplicate/malformed content
  fails closed. Create and mutation writes are transactional, optimistic races
  are reevaluated, restart preserves order/replay state, and migration evidence
  proves an existing Phase 1 binding survives unchanged. No runtime, DI, IPC,
  playback or UI wiring was added.
- The eighth Phase 2B slice adds an unregistered proposal-to-key assignment
  coordinator. It loads an exact approved-plan revision, revalidates and
  compiles it through the trusted resource resolver, then submits the inert
  `KeyBinding` to an idempotent optimistic writer contract. Missing/stale plans,
  invalid resources, unsupported shapes, write conflicts and cancellation fail
  closed. No writer adapter, execution, DI, IPC or UI route was added.
- The ninth Phase 2B slice implements that writer as an unregistered strict
  SQLite binding-draft adapter. Transactional optimistic writes preserve exact
  replay, reject stale/conflicting operation reuse and enforce one draft per
  physical trigger. A bounded version-one snapshot supports the compiler's
  local media/completion sequence shapes and is revalidated before every
  replay or update. Drafts remain separate from live Phase 1 bindings; the
  additive migration preserves existing bindings and adds no execution route.
- The tenth Phase 2B slice adds strict typed draft reads plus an explicit
  compatibility policy. Existing launch/audio/text/website/legacy-sequence
  shapes are classified separately from controlled video and media-completion
  shapes that require a runtime/protocol upgrade; unknown top-level shapes fail
  closed. Reading reuses the complete storage validator and performs no
  promotion, mutation, execution, DI, IPC or UI work.
- The eleventh Phase 2B slice adds an unregistered gated promotion coordinator.
  It requires exact reviewed draft and plan revisions, recompiles the current
  approved plan through the trusted resolver, requires structural equality with
  the stored draft, and delegates only Phase 1-compatible bindings to an
  idempotent live-writer contract. Media-runtime drafts remain blocked. Closed
  write outcomes and cancellation are covered; no concrete writer, DI, IPC, UI
  or execution route was added.
- The twelfth Phase 2B slice implements the compatible live-writer seam as an
  unregistered durable SQLite adapter. It reuses existing binding validation and
  serialization, writes the live binding and SHA-256 operation receipt in one
  transaction, preserves exact replay/conflicting reuse across restart, and
  bounds receipts to 128 per binding. Incompatible media-runtime bindings are
  rejected before mutation. The additive migration preserves live bindings;
  production DI, IPC, UI and execution routing remain unchanged.
- End-to-end integration now exercises the real approved-plan repository,
  assignment draft writer/reader, promotion coordinator and durable live writer
  together. A reviewed Notepad plan creates exactly one live binding and exact
  replay remains inert across the same pipeline; a controlled-video plan is
  retained as a validated draft and never reaches the Phase 1 live table.
- The production-disabled `LocalAutomationWorkflow` facade now composes exact
  proposal confirmation, optimistic plan save, assignment and gated promotion
  in one ordered application boundary. It stops on every closed failure and
  exact retries remain inert. The dedicated `LocalAutomationWorkflow` feature
  flag defaults to false; no App/Agent DI, IPC, UI or execution route enables it.
- IPC protocol `v9` now includes an additive, self-versioned
  `SubmitLocalAutomationWorkflow` command contract. Its schema-one payload uses
  closed enums and bounded identifiers, revisions, UTC timestamps, transient
  intent, trigger, steps, references, permissions and summary fields; malformed
  data is rejected before Agent dispatch. Production registers the dedicated
  Agent gate as false and returns `FEATURE_DISABLED` without touching a
  repository. No App UI sends this command and no workflow persistence or
  execution route is enabled.
- The Agent now owns a strict command mapper and local-workflow composition
  service. It reuses the full IPC validator, maps every enum explicitly, keeps
  transient intent out of the approved/persisted plan, and composes the existing
  SQLite plan, draft and compatible live-binding adapters only after the
  dedicated gate passes. Resource resolution remains fail-closed. Closed
  workflow outcomes map to stable safe response codes; default-disabled
  requests make zero service/repository calls. Test-only enablement proves a
  reviewed compatible text binding reaches the existing durable pipeline.
- A real-process Named Pipe regression now starts the normal production Agent
  with an isolated repository-local data root, submits a fully valid workflow
  command and receives `FEATURE_DISABLED`. It proves the plan, draft,
  promotion-receipt and live-binding tables remain empty, the transient intent
  marker is absent from the Agent log, and a subsequent ordinary protocol-v9
  snapshot still succeeds.
- An internal App submission coordinator now accepts only one exact reviewed
  ready proposal and builds the existing self-versioned command with
  caller-owned identifiers and initial revisions. Both future gates must be
  explicitly enabled; production defaults send zero requests. Proposal changes
  cancel stale work, concurrent submits are suppressed, terminal results
  release transient intent state, and Agent/transport failures map to closed
  safe statuses. It is not connected to XAML or a visible command.
- Workflow contract permission validation now matches the domain analyzer:
  built-in Notepad and reviewed application steps both require the explicit
  launch-application permission.
- Visual keyboard designer with standalone Numpad, full-size ANSI, TKL ANSI,
  and generic ANSI layouts, live key highlighting, capture, unmapped-key
  feedback, action editing, and binding deletion.
- Keyboard Designer responsive smoke coverage now verifies its toolbar, device
  list, keyboard canvas, binding editor, and status bar at 1366x768 and
  1920x1080 in both left-to-right and right-to-left window directions. No
  clipping or unreachable-pane defect was confirmed, so visual dimensions were
  not changed.
- Keyboard-only smoke coverage now runs after layouts are initialized, traverses
  the device panel, physical keycaps, and binding editor, and verifies focused
  off-screen controls scroll into view at 1366x768. The empty physical-device
  list was confirmed unreachable and is now an explicit tab stop.
- Screen-reader semantics now give localized names to context-dependent and
  icon-only Designer controls. Connection, identification, capture, sequence,
  binding, and Designer summary statuses are polite live regions; keycaps expose
  only their key label as the automation name rather than action text.
- The English and Persian dictionaries now have runtime parity coverage. A real
  App smoke switches languages both ways, verifies localized accessible names
  and direction, and confirms existing sequence steps are rebuilt immediately
  in the active language rather than retaining English descriptions.
- Binding-editor commands now fail closed through capture state, invalid
  text/delay input, sequence limits, and pending device selection.
  Agent-dependent actions wait for the Agent-confirmed device identity, and
  repeated async invocation is suppressed while the first request runs.
- Device selection now shows localized pending, confirmed, and failed feedback
  as a polite live region. The process smoke verifies successful confirmation,
  rejected stale selection, rollback to the last confirmed device after a fresh
  snapshot, and suppression of superseded selection responses.
- Keyboard Designer now fails closed immediately when the Agent disconnects:
  pending selection and pressed-key presentation are cleared and all
  Agent-dependent commands are disabled. The real-process reconnect smoke keeps
  Designer open, restarts the Agent, restores the persisted confirmed device,
  clears the transient error, and proves no duplicate selection request occurs.
- Closing the App now has explicit main-window shutdown ownership. A real-process
  smoke closes Keyboard Designer during an in-flight device refresh, verifies the
  original Agent and selected device survive, then reopens the App and confirms
  the same Agent process is reused without a duplicate owner.
- Single-instance ownership is now verified under real process contention: two
  near-simultaneous Agent launches leave exactly one pipe/persistence owner, and
  a duplicate App exits promptly without changing the primary App or Agent
  snapshot.
- Cold start now performs one 750-ms-capped snapshot probe instead of chaining
  up to twenty four-second attempts. The App remains responsive, reports a
  complete unavailable state, and background polling discovers a deliberately
  delayed Agent and clears the transient error without restart or duplication.
- Global `Enable`, `Pause`, and `Disable` controls now share one pending
  handshake. All three lock before IPC, rapid contradictory clicks cannot queue
  another request, and only the Agent response changes the displayed mode.
  Disconnect/reconnect preserves the authoritative mode without stale replay.
- Capture `Start` and `Cancel` now share one pending handshake. Rapid repeated
  or contradictory clicks send one request, capture state changes only from the
  Agent snapshot, and disconnect fails closed. A real-process smoke disconnects
  during active capture and proves reconnect returns to authoritative idle state
  without replaying either command.
- Every binding save/delete entry point now shares one pending mutation lock.
  Rapid repeated or contradictory operations send one request, the binding list
  changes only from the Agent snapshot, and all conflicting editor controls fail
  closed while pending or disconnected. Real-process smoke coverage also proves
  a saved binding survives Agent restart without replay or duplication.
- Saved-binding rows now retain their view-model identity across unchanged
  90-ms snapshots, so a visible Delete button is not rebuilt between mouse-down
  and mouse-up. Dashboard and Designer deletion regressions are covered and one
  click produces one confirmed deletion.
- Device nickname and layout mutations now share one pending handshake. Rapid
  repeated or contradictory clicks send one request, both controls fail closed
  until the Agent snapshot confirms the result, and real-process restart
  coverage restores the persisted nickname/layout without replay or duplication.
  Nicknames are also bounded to the existing 64-character contract before IPC.
- Manual device scans now admit one request, suspend polling, and discard any
  older in-flight poll response. Selection and identification fail closed until
  the scan snapshot arrives. Identification is one non-restartable 15-second
  session; timeout or Agent loss clears it, and reconnect never restarts it.
- Foreground Agent requests now own the App snapshot handshake while pending.
  Snapshot polling is bounded to one in-flight request, older poll responses
  cannot overwrite a newer mode, capture, binding, device-setting, scan, or
  selection result, and foreground failure releases ownership so polling can
  reconnect without replay.
- App shutdown now cancels queued and in-flight Agent work without applying a
  late snapshot or reporting a false disconnect. Poll and foreground timeouts
  release their transient ownership, later polling can reconnect, and
  `AgentClient` disposal no longer races a pending request-gate release.
- The repository publish script now has fresh end-to-end evidence for the
  portable x64 bundle. The packaged App started its colocated Agent, reached
  connected state, opened Dashboard, Keyboard Designer, and AI Action Lab via
  UI Automation without injected key input, and both processes exited cleanly
  through the normal App close and Agent `Shutdown` request.
- Dark gaming-oriented UI shell, Persian/English resources, focus/contrast
  smoke checks, and restart/reconnect/privacy integration coverage.
- `tools/scripts/Run-Phase1.ps1` now runs the existing Release build, matching
  the documented handoff workflow.
- Release launch now selects the built x64 output and resolves the matching
  Agent output path with and without an explicit platform directory.
- The canonical post-restart hardware check passed: one external-key press ran
  the saved action and three equivalent laptop-key presses ran zero actions.
  Phase 1 is accepted.
- The focused Phase 1 UI-polish pass improved card depth, typography, live
  connection-state colors, empty device/binding states, destructive-action
  styling, and Designer overflow without changing behavior.
- Phase 1 Persian/English localization now covers Dashboard diagnostics,
  capture/status text, device identification, binding/action labels, and the
  Smart Action Lab. Technical identifiers are isolated as left-to-right runs
  inside Persian text, and both Dashboard and Smart Action Lab were visually
  checked in RTL mode.
- Community Phase A now has an inert `KeyDeckStudio.Identity`
  boundary with versioned validated `UserAccount`, `ExternalIdentity`,
  `CreatorProfile`, `UserSession`, and hashed `RefreshTokenRecord` contracts.
  It depends only on Core for shared disabled future taxonomy; Accounts remain
  disabled, the local App and Agent have no dependency on this assembly, and no
  API host, provider, database, credential or network behavior was added.
- Community Phase A now also includes pure S256 PKCE, short-lived single-use
  authorization-code, exact loopback redirect, atomic-consume, and token-family
  revocation contracts. Concurrent consume and refresh-token reuse behavior are
  covered by test-only in-memory fakes; no executable API or real credential
  operation exists.
- Community Phase A now includes deterministic account-linking and
  session-lifecycle policies: exact issuer/subject ownership, recent-auth checks,
  final-identity protection, logout/logout-all, monotonic security invalidation,
  refresh rotation and bounded family revocation. The policies remain disabled,
  in-memory and independent of the App/Agent.
- Community Phase A now has a single atomic Identity repository/use-case
  contract covering account/link, authorization code, session and refresh-token
  family state. Its only implementation is a thread-safe test fake proving
  concurrent uniqueness, cancellation and rollback; no production persistence
  exists.
- Community Phase A now has a pure fail-closed Identity startup gate. Every
  remote capability defaults false, incomplete prerequisites return explicit
  blocked reasons, protected configuration carries references rather than
  secrets, and diagnostics redact references/origin.
- Phase 2D began after explicit user approval with a separate disabled
  `KeyDeckStudio.Community.Api` executable. It always evaluates the disabled
  startup configuration and maps only cache-disabled, detail-free liveness and
  readiness routes. Real loopback HTTP coverage proves liveness is `200`,
  readiness remains `503`, a representative account route is `404`, and the
  server-identification header is absent. App and Agent do not reference or
  start it; no account, credential, provider, database or migration behavior
  exists.
- The second Phase 2D slice adds a strict versioned configuration loader for
  non-secret capability intent, opaque protected-reference IDs and a public
  HTTPS origin. Unknown keys, malformed values, partial references and unsafe
  origins return the complete disabled configuration. Repository readiness and
  migration currency are not configurable and remain false, so configuration
  alone cannot make the health-only host ready.
- The third Phase 2D slice adds pure composition of deployment intent with
  runtime-owned readiness evidence. Evidence is UTC-bound, expires within five
  minutes and must match the exact configured opaque references. Invalid,
  stale or mismatched evidence returns the complete disabled configuration.
  Production supplies only immutable unavailable evidence; no probe, resolver
  or secret access was registered. All 13 focused composition cases and the
  real-process health regression pass.
- The fourth Phase 2D slice adds a cancellation-aware async readiness source
  behind a hard five-second maximum read. Production performs one one-second
  startup read from a stateless null source; no polling or external I/O occurs.
  Timeout returns unavailable evidence while caller cancellation propagates.
  All 7 focused reader cases and the real-process health regression pass.
- The fifth Phase 2D slice validates the final endpoint manifest before the
  listener runs. Exactly the two static `GET` health routes are permitted;
  missing, duplicate, dynamic, extra, multi-method or mutating routes fail
  startup generically. All 9 focused manifest cases and the real-process health
  regression pass.
- The sixth Phase 2D slice applies deterministic security headers to every
  health-host response. Unknown paths and unsupported methods now share one
  bounded generic 404 body without route-method or server-brand disclosure;
  `HEAD` returns an empty body. Real-process assertions cover live, ready,
  unknown `GET`, unsupported `POST` and `HEAD`.
- The seventh Phase 2D slice fixes conservative Kestrel limits for the
  health-only process: no body consumption, bounded header count/bytes and
  request line, short header/keep-alive timeouts, bounded connections and no
  upgrades. Framed bodies are rejected generically without being read. The
  exact-options test and extended real-process regression pass.
- The eighth Phase 2D slice accepts only a versioned bounded Port and creates
  one code-backed IPv4-loopback HTTP/1 listener. Address/URL settings fail
  closed, and a real-process test proves an external wildcard
  `ASPNETCORE_URLS` value creates no second listener. All 13 focused listener
  configuration cases pass.
- The ninth Phase 2D slice adds immutable `GET /v1/capabilities` discovery.
  Schema version one reports Accounts, Google, Email and Creator Profiles as
  hard-coded false and exposes no internal readiness reason or reference.
  The exact startup manifest now permits three reviewed `GET` routes. Its
  focused document, 10 manifest and real-process assertions pass; App and Agent
  remain unmodified.
- The tenth Phase 2D slice adds a separate provider-neutral Community Identity
  persistence model. Its five reviewed tables cover accounts, exact external
  identities, sessions, hashed refresh tokens and hashed one-time authorization
  codes. Explicit bounds, unique lookup indexes, optimistic revisions and
  restricted deletion are enforced by metadata and six focused tests. No
  provider, connection, migration, seed, repository implementation or runtime
  registration exists, and App/Agent remain unchanged.
- The eleventh Phase 2D slice adds a strict unregistered persistence
  deployment-intent loader. It accepts only version one, exact `PostgreSql`, an
  opaque protected connection reference, a 1-30 second command timeout and a
  1-100 maximum pool size. Secret-bearing, runtime-owned, unknown, partial and
  malformed settings fail closed to the unconfigured default. All 27 focused
  cases and the complete 220-test Integration suite pass; no provider,
  resolution, connection or readiness behavior was added.
- The twelfth Phase 2D slice adds an unregistered bounded protected-reference
  resolver seam. Resolved values use private 1-4096 byte owned buffers that
  redact diagnostics and zero their copy on dispose/finalization. Resolution
  validates the opaque reference, has a hard five-second ceiling, propagates
  caller cancellation, closes adapter failures and disposes late results.
  Production exposes only a stateless unavailable resolver. All 12 focused
  cases and the complete 232-test Integration suite pass.
- The thirteenth Phase 2D slice pins stable Npgsql EF Core 10.0.3 and adds one
  generated offline PostgreSQL migration/snapshot for the reviewed five-table
  Identity model. The design-time factory configures no connection string.
  Seven tests generate SQL without opening a database and verify exact tables,
  provider types, bounds, unique security indexes, restricted foreign keys, no
  Identity seed/credential material and no snapshot drift. The complete
  239-test Integration suite passes and `dotnet ef` reports no pending model
  changes. Nothing applies the migration or claims schema readiness.
- The fourteenth Phase 2D slice adds an unregistered hardened but unopened
  Npgsql data-source factory. It accepts only owned protected bytes containing
  one non-local DNS host, port, bounded database/user names and password;
  rejects all other connection options; enforces full TLS hostname validation,
  redacted diagnostics and reviewed timeout/pool bounds; and
  releases provider-owned credential state with its disposable handle. All 26
  focused cases and the complete 265-test Integration suite pass. Production
  does not invoke the factory, and no connection was opened.
- The fifteenth Phase 2D slice adds one deliberately narrow unregistered
  create-or-link EF adapter. It validates before context creation, uses a
  serializable transaction, revalidates persisted rows, applies the existing
  pure link policy, bounds links per account and commits a new account/link
  together with zeroed server-owned revisions. All 10 focused cases and the
  complete 275-test Integration suite pass. The adapter does not implement the
  complete repository port and has no API registration.
- The sixteenth Phase 2D slice implements the existing read-only Identity port
  with exact no-tracking account/link lookups and capped 64-record
  session/token-family snapshots. Every mapped row is revalidated, oversized
  persisted collections fail closed, and bounded results have stable ordering.
  All 9 focused cases, 10 create-or-link regressions and the complete 284-test
  Integration suite pass. The reader remains unregistered.
- The seventeenth Phase 2D slice adds a narrow serializable unlink adapter. It
  validates before context creation, caps and revalidates owned links, reuses
  the pure unlink policy, and commits only an exact allowed removal. Missing
  account, stale authentication, other-account identity and final-identity
  cases remain unchanged. All 7 focused cases and the complete 291-test
  Integration suite pass; no API registration exists.
- The eighteenth Phase 2D slice adds narrow serializable hashed refresh-token
  rotation. It reuses the pure transition, writes only for `Rotated`, rejects
  successor ID/hash collisions, increments the optimistic current revision and
  inserts the pre-hashed successor at revision zero in one transaction. All 8
  focused cases pass. The complete 299-test Integration suite passed on rerun;
  one unrelated local-video tamper test failed once transiently and passed both
  its immediate isolated rerun and the complete rerun.
- The nineteenth Phase 2D slice implements the existing authorization-code
  consumer port with a serializable exact hash lookup. Persisted rows are
  revalidated; exact redirect/PKCE, expiry and one-time rules come from the pure
  transition; and only `Consumed` updates the timestamp and optimistic
  revision. All 7 focused cases and the complete 306-test Integration suite
  pass. Plaintext codes/verifiers and API registration remain absent.
- The twentieth Phase 2D slice implements the token-family revoker port with a
  serializable transaction. It caps sessions/tokens at the existing 64/128
  policy limits, revalidates all rows, reuses the pure family transition and
  increments revisions only for actual changes. Missing/repeated families are
  idempotent. All 7 focused cases and the complete 313-test Integration suite
  pass; no production registration exists.
- The twenty-first Phase 2D slice adds narrow serializable single-session
  logout. It loads one exact session and at most 128 hashed family records,
  composes the pure logout/family transitions and increments revisions only on
  changed rows. Missing sessions return null and repeats are idempotent. All 7
  focused cases and the complete 320-test Integration suite pass; no runtime
  registration exists.
- The twenty-second Phase 2D slice adds narrow serializable account-wide
  logout. It caps 64 sessions, 128 tokens per family and 8192 tokens total,
  revalidates all rows, advances the account security version/revision and
  composes the pure logout-all/family transitions. All 8 focused cases and the
  complete 328-test Integration suite pass; no production composition exists.
- The twenty-third Phase 2D slice composes every reviewed adapter behind one
  unregistered `IIdentityWorkflowRepository`. It adds no persistence behavior:
  every call delegates to the existing bounded reader or transactional adapter
  over one context factory. All 3 focused composition/isolation cases and the
  complete 331-test Integration suite pass. The API service container remains
  unchanged.
- The twenty-fourth Phase 2D slice adds one unregistered disposable ownership
  boundary for the hardened unopened Npgsql handle, EF context factory and
  complete repository. Disposal blocks repository/context reuse before network
  access, releases provider-owned credential state once and keeps diagnostics
  redacted. All 5 focused cases and the complete 336-test Integration suite
  pass. No connection was opened or service registered.
- The twenty-fifth Phase 2D slice adds one opt-in loopback-only PostgreSQL
  acceptance test. A disposable PostgreSQL 17 container received the reviewed
  migration from an empty database, converged with no pending migration and
  exposed exactly the five Identity tables. The composed unregistered
  repository then passed exact read/write, duplicate-ID rollback and concurrent
  issuer/subject uniqueness; the losing serializable transaction hit the
  expected PostgreSQL `40001` and left no partial account. The container,
  tmpfs-backed data and newly downloaded image were removed after the run.
  App/Agent registration and runtime capabilities remain unchanged.
- The twenty-sixth Phase 2D slice handles that observed create-or-link race
  with at most three complete transaction attempts. Only definitively aborted
  PostgreSQL serialization/deadlock states (`40001`/`40P01`) are retried with
  bounded cancellable delays; uniqueness, connectivity and unknown failures
  fail immediately. Three focused cases prove success, exhaustion and no retry
  for uniqueness. The repeated real PostgreSQL race converged to the existing
  `LinkedToDifferentAccount` decision without a leaked provider exception.
- The twenty-seventh Phase 2D slice completes real DNS/TLS acceptance against
  an official ephemeral Neon PostgreSQL deployment. The hardened production
  factory opened the connection with `SslMode=VerifyFull`, validated the public
  certificate chain and exact DNS hostname, applied the reviewed migration,
  exercised repository rollback/concurrency and removed the test schema.
  Mandatory certificate-revocation checking was removed after real evidence
  showed it rejected the otherwise valid deployment; Npgsql documents that
  optional extension as unsupported by some providers/CAs and defaults it off.
  `VerifyFull` and every trust, hostname, payload and redaction boundary remain.
- The twenty-eighth Phase 2D slice adds an unregistered read-only schema
  readiness probe. It compares the exact known/applied migration sequence and
  returns only `Unavailable`, `Stale` or `Current`. The caller-selected timeout
  is capped at five seconds; internal timeout and known provider failures close
  to unavailable while caller cancellation propagates. Nine focused cases
  cover current, missing/unknown migrations, provider failure, timeout,
  cancellation and invalid bounds. Production still registers only the null
  readiness source.
- The twenty-ninth Phase 2D slice adds an unregistered adapter that converts
  the bounded schema result and separately resolved exact opaque references
  into existing short-lived UTC readiness evidence. Evidence lifetime is
  capped at five minutes, invalid references fail at construction, provider
  failure remains generic and caller cancellation propagates. It performs no
  migration, polling, secret resolution or background work, and production
  still uses the immutable unavailable source.
- The thirtieth Phase 2D slice adds an unregistered coordinator for the two
  exact protected references. Both resolutions share one five-second maximum
  operation bound, returned secret buffers are always disposed, missing
  resolution removes only its exact readiness claim, and internal timeout
  returns immutable unavailable evidence. No secret value reaches schema
  readiness, diagnostics or persistent state.
- The thirty-first Phase 2D slice adds an unregistered read-only Windows
  Credential Manager resolver. It accepts only `ManagedSecretStore`, confines
  target names to `KeyDeckStudio/`, reads only the current user's generic
  credential, frees native memory and clears the intermediate managed buffer.
  It never writes, lists or deletes credentials and requires no elevation.
- The thirty-second Phase 2D slice adds an unregistered owned repository
  bootstrap. It validates intent before resolution, resolves only the exact
  connection reference, builds the existing hardened unopened data source,
  disposes the temporary secret and returns only a disposable repository
  composition. Failures expose four generic categories and never connection
  content.
- The thirty-third Phase 2D slice adds an explicit real Windows acceptance
  test. Three unique session credentials are created, read only through the
  production Credential Manager adapter, used for unopened PostgreSQL
  bootstrap plus migration/readiness evidence, then deleted. The temporary
  remote schema and every managed secret buffer are cleared in `finally`.
- The thirty-fourth Phase 2D slice requires an exact unencrypted PKCS#8 ECDSA
  P-256 key for `ES256` and an exact versioned Google registration JSON.
  Complete key consumption, curve, bounded visible-ASCII fields, client-ID
  suffix, duplicate/unknown/escaped fields and malformed payloads are checked.
  Readiness now claims each reference only after its payload passes validation.
- The thirty-fifth Phase 2D slice adds an unregistered owned non-exporting
  `ES256` signing handle. It imports through the shared exact validator, signs
  only 1-16384 byte inputs with SHA-256 into the required 64-byte IEEE P1363
  form, serializes signing/disposal and rejects use after disposal. It exposes
  no key export, JWT or claim API.
- The thirty-sixth Phase 2D slice defines the pure access-token envelope and
  current-state policy. It permits only exact HTTPS issuer/audience, opaque
  account/session/token IDs, nonnegative security version, whole-second UTC
  timestamps, a 15-minute maximum lifetime, 30-second maximum not-before
  backdating and one bounded ASCII key ID. Expiry is exclusive and diagnostics
  redact identity values.
- The thirty-seventh Phase 2D slice adds an unregistered canonical compact-JWT
  codec over the owned `ES256` handle. It fixes the algorithm/header and exact
  ten-claim payload, caps the token at 4096 characters, requires canonical
  JSON/base64url, verifies the signature before claim parsing and then applies
  issuer, audience, key, time and security-version policy. No route, storage or
  App/Agent registration exists.
- The thirty-eighth Phase 2D slice adds unregistered access-token issuance
  admission. It requires a validated active account, exact owned live session
  and matching owned account security state. Injected time and ID seams are the
  only generated facts; expiry is capped by both the 15-minute token lifetime
  and session expiry. Invalid/future/foreign/revoked state and unavailable
  signing fail closed without a token.
- The thirty-ninth Phase 2D slice adds a pure canonical Google OpenID
  authorization-request builder. It fixes the official endpoint,
  authorization-code response, `openid email profile` scope, future callback
  path and `PKCE S256`; requires distinct canonical 256-bit state/nonce values;
  reuses the exact bounded client-ID policy; and redacts the entire attempt and
  URI. It performs no network request and registers no callback route.
- The fortieth Phase 2D slice defines provider-neutral single-use authorization
  attempt state. It stores only canonical SHA-256 hashes of state/nonce, the
  desktop redirect/challenge and an opaque attempt-owned transient-secret lease
  for the provider PKCE verifier. Fixed-time state comparison, ten-minute
  expiry, optimistic revision and replay rejection are pure; only an atomic
  consumer port exists, with no migration or implementation.
- The forty-first Phase 2D slice adds an internal unregistered in-memory
  reference adapter capped at 128 attempts. Concurrent callback consumption has
  one winner; a provider verifier can be taken once only after consumption;
  expiry, pruning, take and disposal remove entries and zero owned buffers.
  Cancellation and short destinations preserve state safely. It is not a
  production or multi-instance store.
- The forty-second Phase 2D slice defines a strict normalized Google callback
  with exactly code or a closed error, canonical 256-bit state and generic
  public outcomes. Its unregistered exchange port borrows disposable code and
  provider-PKCE buffers, requires a consumed Google attempt and can return only
  a canonical verified identity or a closed failure—never provider tokens.
- The forty-third Phase 2D slice adds an internal unregistered callback
  coordinator. It hashes returned state, atomically consumes the exact attempt,
  takes its verifier once and invokes exchange only for a successful code
  callback. Error callbacks clear state without exchange; concurrent replay has
  one exchange winner; code/verifier buffers are disposed on success, rejection
  and failure; cancellation propagates.
- The forty-fourth Phase 2D slice adds unregistered token-endpoint and JWKS
  verification seams plus a token-free coordinator. A bounded successful JSON
  response must contain one access token, positive expiry, exact `Bearer` type
  and compact ID token. Only the ID token reaches the verifier; temporary
  response/token buffers are cleared and no provider token reaches the result.
  Fake ports cover malformed input, closed failures, redaction and cancellation.
- The forty-fifth Phase 2D slice adds an immutable bounded Google JWKS parser
  and a local `RS256` verifier behind the existing seam. Signature verification
  precedes claim parsing; issuer, audience/`azp`, time, nonce hash and stable
  subject are checked before returning only a canonical external identity.
  Generated fake RSA keys cover forgery, JOSE confusion and malformed JWKS.
- The forty-sixth Phase 2D slice adds a bounded single-flight JWKS cache over
  an injected source and `TimeProvider`. Fresh immutable snapshots are shared;
  concurrent cold/expired calls have one refresh; cancellation is waiter-local;
  expired keys are never served after malformed or unavailable refreshes, even
  after clock rollback. The cached verifier remains internal and unregistered.
- The forty-seventh Phase 2D slice adds an internal fixed-HTTPS Google JWKS
  source. Its default handler disables redirects, cookies, credentials and
  decompression; requests have bounded timeout/cancellation, require the exact
  final URI, strict JSON content headers, at most 64 KiB and usable cache
  freshness. Every test uses an injected fake handler; no real request occurs.
- The forty-eighth Phase 2D slice adds an internal fixed-HTTPS Google token
  endpoint transport. It resolves and validates the exact protected provider
  registration, requires the reviewed client ID, sends only the six fixed OAuth
  form fields and zeroes the sensitive form after use. Redirects, changed final
  URIs, malformed or oversized responses, timeouts and transport failures fail
  closed. Every test uses fake resolution and HTTP; the transport is not
  registered.
- The forty-ninth Phase 2D slice adds one owned unregistered Google exchange
  composition. It wires the fixed token transport and separate fixed JWKS
  source through the single-flight cache, local `RS256` verifier and token-free
  coordinator. Handler ownership and partial-construction cleanup are explicit;
  generated keys and fake HTTP prove the complete path without runtime
  registration.
- The fiftieth Phase 2D slice adds an owned unregistered Google callback-flow
  composition over the bounded in-memory attempt store and verified exchange
  composition. Exact state consumes once, the stored verifier is cleared before
  exchange, denial consumes without network, wrong state leaves the exact
  attempt usable and replay cannot exchange twice. No callback route exists.
- The fifty-first Phase 2D slice adds a pure strict parser from decoded ordered
  callback query pairs to the reviewed normalized callback. It accepts only
  exact single `state` plus one `code` or closed `error`, rejects ambiguity and
  bounds, and receives the server-selected opaque attempt ID separately so
  query data cannot choose it. It parses no raw URI and registers no route.
- The fifty-second Phase 2D slice adds short-lived server-owned Google callback
  correlation. A canonical 256-bit browser reference is hashed before storage,
  resolves the attempt ID outside query data, and is inserted and cleared
  atomically with the state and transient verifier. Wrong references and
  malformed callbacks do not consume a valid attempt; successful completion,
  expiry, pruning and disposal clear its correlation. The resolver is composed
  with the strict query parser and callback flow but remains unregistered; no
  cookie or HTTP route exists.
- The fifty-third Phase 2D slice adds owned Google authorization-attempt
  preparation. Independent CSPRNG fills create opaque IDs, state, nonce,
  provider PKCE verifier and browser correlation; only derived hashes and the
  transient private verifier are stored atomically. Temporary buffers are
  cleared, diagnostics redact correlation material, and the owned result
  contains only the authorization URI and disposable browser reference. The
  preparer is composed into the disabled callback flow but remains unregistered.
- The fifty-fourth Phase 2D slice adds a framework-neutral callback-cookie
  policy containing no cookie value. The exact fixed name and callback path
  require `Secure`, `HttpOnly`, `SameSite=Lax`, UTC timestamps and a lifetime
  aligned with the five-minute attempt. A separate exact deletion descriptor
  preserves scope and security flags. All hostile metadata mutations fail
  closed; no HTTP header or cookie is emitted.
- The fifty-fifth Phase 2D slice adds a pure browser-response policy for
  verified, cancelled and failed Google callbacks. It emits only fixed bounded
  ASCII plain-text descriptors, requires no-store/no-referrer/nosniff metadata,
  excludes identity and provider details, and always pairs completion with the
  exact cookie-deletion descriptor. It performs no HTTP operation.
- The fifty-sixth Phase 2D slice adds a strict framework-neutral callback
  request adapter. It bounds exactly two decoded query pairs and one borrowed
  correlation-cookie value before invoking the owned flow, maps failures to the
  generic browser response, propagates caller cancellation, and never copies or
  disposes the borrowed secret. It remains fake-only and unregistered.
- The fifty-seventh Phase 2D slice adds a framework-neutral callback response
  writer. It revalidates the descriptor, writes status and fixed headers before
  exactly one cookie deletion and the bounded body, clears temporary bytes, and
  never retries a partially failed sink. It emits no real HTTP response.
- The fifty-eighth Phase 2D slice composes the bounded request adapter and exact
  response writer behind one fake-only host coordinator. Cancellation before or
  during the flow writes nothing; invalid input produces one generic failure;
  sink failure never retries flow or deletion; borrowed secret ownership stays
  with the caller. No host framework is registered.
- The fifty-ninth Phase 2D slice adds one owned unregistered Google
  authorization host composition. It joins CSPRNG preparation, the verified
  callback flow, bounded host coordination and fake response output behind one
  lifetime, and rejects preparation or callback after disposal. Generated keys
  and fake HTTP prove the full browser path without runtime registration.
- The sixtieth Phase 2D slice adds strict unregistered ASP.NET callback
  adapters. The request reader accepts only the exact HTTPS `GET` path, one
  canonical correlation cookie and two bounded single-value decoded query
  fields without reading form or body; its owned lease clears the copied
  secret. The response sink revalidates exact secure cookie deletion and emits
  only the reviewed fixed response. No route or runtime registration exists.
- The sixty-first Phase 2D slice composes those adapters with the owned
  authorization host behind one disposable, unregistered `HttpContext`
  boundary. Invalid input emits only the generic failure, valid request leases
  are disposed, and pre-cancellation writes nothing. Generated keys and fake
  HTTP prove the complete callback without a route or server.
- The sixty-second Phase 2D slice adds the unregistered ASP.NET
  authorization-start writer. It revalidates the fixed Google endpoint, exact
  HTTPS callback, secure cookie metadata and canonical correlation, emits one
  no-store `302`, clears temporary bytes and always disposes the prepared
  secret. No route or runtime registration exists.
- The sixty-third Phase 2D slice composes preparation and the exact
  authorization-start response inside the owned unregistered ASP.NET host.
  Failed preparation and pre-cancellation write nothing, success transfers
  secret ownership directly to the consuming writer, and disposed use is
  rejected. The complete start/callback host remains unregistered.
- The sixty-fourth Phase 2D slice adds the pure Guest Mode account boundary.
  Local automation, local media, local playlists and keyboard personalization
  remain available without Accounts. Every cloud, Community, upload,
  publishing and social operation requires its independent gate plus a
  matching authenticated active account. It has no runtime registration.
- The sixty-fifth Phase 2D slice adds disabled email-authentication security
  contracts: canonical bounded ASCII address identity, disposable password
  input, opaque hasher/verifier references, hashed 30-minute one-use recovery
  ownership, independent readiness gates and non-enumerating delivery-start
  results. No password algorithm, store, migration, sender or route exists.
- The sixty-sixth Phase 2D slice adds pure exact-revision email credential
  transitions. Registration is idempotent without revealing address collision;
  verification and recovery require purpose-bound, owner-bound, unexpired,
  unconsumed fixed-time-matched proofs. Recovery requires a verified address
  and a new opaque password reference. No persistence or runtime exists.
- The sixty-seventh Phase 2D slice adds a narrow atomic email credential
  repository port and a thread-safe in-memory test adapter. Registration,
  purpose-bound proof insertion and exact-proof consumption are one mutation
  boundary; failed and stale operations preserve both credential and proof
  state. Only canonical addresses, opaque password references and proof
  digests cross the boundary. No production persistence or runtime exists.
- The sixty-eighth Phase 2D slice adds an unregistered email sign-in
  coordinator. It orders existing readiness admission, canonical lookup,
  opaque password verification and exact active-account validation, owns and
  disposes the candidate secret, and returns an account ID only on complete
  authentication. Every failure remains the same generic public result; no
  equal-timing claim, session creation or runtime registration is added.
- The sixty-ninth Phase 2D slice adds an atomic account-plus-email registration
  boundary. The exact account owner and unverified credential commit together;
  concurrent canonical-address races create one pair and expose only accepted
  public results. The coordinator owns the candidate password and receives
  only an opaque reference from a fake hasher. No production password,
  persistence, delivery, route, session or runtime exists.
- The seventieth Phase 2D slice adds owned email-verification proof
  preparation. A fake source creates one bounded token, a fake hasher produces
  only its canonical digest, and a reservation commits only after fake delivery
  accepts it. Every failure rolls the reservation back and disposes the raw
  token. Missing and already verified addresses remain indistinguishable
  accepted no-ops. No sender or runtime implementation exists.
- The seventy-first Phase 2D slice adds owned email-verification completion.
  The presented token is hashed and disposed, then only its canonical digest,
  exact proof ID and exact credential revision reach the atomic repository.
  Concurrent consumption has one mutation and exact replays are idempotent;
  wrong tokens and stale revisions share one generic public failure.
- The seventy-second Phase 2D slice adds the owned password-recovery proof
  flow. Preparation requires an already verified address and stores a
  purpose-bound digest only after fake delivery acceptance. Completion consumes
  the exact proof/revision and replaces the credential with a different opaque
  password reference. Raw tokens are disposed and rejected states remain
  generic; no password or sender implementation exists.
- The seventy-third Phase 2D slice adds staged opaque password-credential
  leases. Registration commits the lease only after its atomic writer succeeds;
  recovery commits only after exact replacement. Address-race losers, rejected
  proofs, failures and cancellation roll back the staged reference. Raw
  passwords and presented proof tokens remain owned and are always disposed.
- Community Phase A now includes bounded transport-neutral Identity API
  contracts for authorization, callback completion, redemption, refresh and
  logout operations. Protocol/deadline/correlation/proof validation fails
  closed, diagnostics redact sensitive inputs, and public errors are generic.
  No Identity HTTP route or handler exists.
- Community Phase A now includes pure per-operation abuse budgets, generic
  bounded retry metadata, and atomic replay/idempotency contracts. Sensitive
  authorization operations have independent stricter budgets than logout;
  concurrent replay registration has one winner, completed requests are not
  re-executed, and mismatched request-ID reuse fails closed. Only a thread-safe
  test implementations exist; no middleware, raw client address, production
  storage or network behavior was added.
- Community Phase A now includes an internal fail-closed Identity admission
  pipeline. Startup and typed request validation run before mutation; replay
  registration and rate-limit consumption then occur behind one atomic
  boundary. Tests prove blocked/invalid requests make no admission call,
  throttling creates no replay entry, replay mismatch consumes nothing again,
  and every typed operation maps to its independent budget. No handler, route,
  provider call or production implementation exists.
- Community Phase A now includes a pure admitted-request completion lifecycle.
  A short-lived lease separates admission from future domain commit; success
  and terminal failure complete replay, retryable failure releases it, duplicate
  completion is idempotent, and conflicting/expired/mismatched completion fails
  closed. Minimal audit descriptors are redacted, and the only implementation
  remains the thread-safe test admission store.
- Community Phase A now includes additive Creator Profile assets, counters,
  editable fields, optimistic revisions and an atomic repository boundary while
  preserving the original `CreatorProfile` constructor. Exact normalized
  usernames are unique; concurrent creates/updates, cancellation and injected
  rollback are tested. User commands cannot author projected counters, asset
  references contain no paths/URLs, and no production persistence or UI exists.
- Community Phase A now includes pure Creator Profile read authorization and a
  bounded public projection. Accounts/Community gates, account status,
  owner/non-owner context and private/public visibility fail closed. Projection
  decisions bind to an exact account/revision, omit ownership and revision, and
  reveal optional country/social links only through explicit disclosure flags.
  No route, discovery feature or public UI exists.
- Community Phase A now includes separate server-owned Creator Profile
  disclosure preferences. Authenticated owner-only create/update operations use
  optimistic revisions and an atomic test repository; anonymous/non-owner
  writes, cancellation and injected failure preserve state. Missing preferences
  disclose neither country nor social links, and no settings UI or endpoint was
  added.
- Community Phase A now includes a pure, revisioned account-deletion workflow.
  Recently authenticated owners may request or cancel before cleanup; server
  progress requires session-revocation and explicit retention receipts. Replay,
  stale revisions, legal holds, terminal completion and cancellation boundaries
  are tested. No data, session, file or account is actually mutated.
- Community Phase A now includes a pure, expiring account-data export workflow.
  Recently authenticated owner requests, optimistic revisions, exact replay,
  cancellation and expiry are tested. A snapshotted manifest allowlists owner
  categories and requires every credential/secret/abuse/cross-user exclusion.
  No data is queried and no file, archive, path or download URL is created.
- Community Phase A now has one audited cross-workflow capability policy for
  authentication, sessions, Creator Profile, disclosure, deletion and export.
  Disabled gates authorize nothing; unavailable accounts cannot start unrelated
  work, logout remains available for containment, and every denial has the same
  generic public result. All future feature defaults remain false.
- Community Phase B now has its first disabled contract: private media-upload
  admission using the existing Core media type/visibility taxonomy. Accounts
  and Uploads gates, active ownership, Private visibility, exact initial
  audio/video extension-MIME pairs and declared size limits fail closed. No
  file, bytes, object key, signed URL, storage, worker or route exists.
- Community Phase B now includes atomic, short-lived private-upload quota
  reservations. Exact/conflicting replay, concurrent count and byte limits,
  owner cancellation, server expiry, cancellation tokens and injected rollback
  are tested with a thread-safe fake. Terminal reservations release quota once;
  no transfer location, credential or production persistence exists.
- Community Phase B now includes an immutable server-owned quarantine-completion
  receipt and pure transition. Exact reservation revision, owner, observed size,
  UTC deadline and lowercase SHA-256 validation fail closed. First completion
  releases quota once; exact replay releases nothing and conflict is rejected.
  No bytes, storage, scanner, route, worker or production repository exists.
- Community Phase B now includes immutable server-owned quarantine-inspection
  facts and a pure eligibility gate. Detected MIME, signature agreement, malware
  and bounded decode outcomes bind to the exact completed object and reservation
  revision. Missing, unsafe, stale and conflicting facts fail closed. No file,
  scanner, decoder, worker, route or persistence implementation exists.
- Community Phase B now includes immutable server-extracted media metadata and
  a pure type-specific policy. Short audio and video meme duration, stream and
  dimension limits bind to the exact accepted inspection. Impossible, stale,
  mismatched and conflicting facts fail closed; client commands cannot author
  extracted values. No extractor, decoder, worker or persistence exists.
- Community Phase B now includes server-owned, allowlisted processing leases
  with bounded time, memory, derived-output bytes, attempts and lifetime.
  Creation, completion and expiry use exact binding, revisions and deterministic
  replay. No executable, arguments, codec, worker, process, queue or persistence
  implementation exists.
- Community Phase B now includes immutable server-owned derived-output manifests
  with exact per-profile role sets, distinct opaque object IDs, observed sizes,
  server SHA-256 values and lease-total enforcement. Mutable input collections
  are snapshotted and stale/conflicting manifests fail closed. No artifact,
  object-store operation, worker, route or persistence exists.
- Community Phase B now includes server-owned processed-media asset drafts bound
  to exact owner, media type, manifest, job revision and opaque outputs. Drafts
  are forced Private, moderation Pending and revision one; input references are
  snapshotted and replay is deterministic. No public URL, counter, moderation,
  publication, route or persistence implementation exists.
- Community Phase B now includes bounded owner-editable metadata for private
  processed-media drafts. Authenticated exact-owner and optimistic-revision
  checks protect trimmed NFC title/description, allowlisted category,
  normalized Persian/English tags and compatible source/license declarations.
  Tags are snapshotted and replay is structural; processing facts, outputs,
  owner, visibility, moderation and counters remain immutable. No submission,
  route, persistence, network, storage or UI implementation exists.
- Community Phase B now includes an immutable server-owned moderation-intake
  receipt bound to an authenticated exact-owner request, draft revision,
  manifest/job facts, processed outputs and editable-metadata snapshot. Missing
  metadata, stale or changed snapshots and conflicting replay fail closed. The
  asset remains Private/Pending and no queue, reviewer, decision, publication,
  route, persistence, network, storage or UI implementation exists.
- Community Phase B now includes one immutable server-owned moderation review
  decision bound to the exact intake and trusted reviewer authorization
  revision. Only Approved/Rejected with compatible closed reason codes validate;
  untrusted reviewers, altered bindings and conflicting replay fail closed.
  Owner commands author no review facts, an approved result leaves the asset
  Private/Pending, and no publication, delivery, moderator UI, queue, route,
  persistence, network or storage implementation exists.
- Community Phase B now includes an exact-owner safe moderation-result
  projection bound to the complete decision snapshot. It exposes only asset ID,
  reviewed revision, Approved/Rejected, safe actionable reason, decision time
  and a closed next action. Reviewer/intake/authorization details and delivery
  facts are excluded; approval performs no automatic action. No UI, route,
  persistence, network, storage or notification implementation exists.
- Community Phase B now includes one bounded exact-owner appeal against an exact
  Rejected private-media decision. The owner-visible decision tuple binds a
  trimmed NFC plain-text statement capped at 1,000 characters to an immutable
  Pending receipt. Approved/missing decisions, stale bindings, malformed text
  and conflicting replay fail closed. The decision and Private/Pending asset stay
  unchanged, with no appeal review, UI, notification, route, persistence,
  network or storage implementation.
- Community Phase B now includes one immutable appeal resolution from a trusted
  human moderator distinct from the original reviewer. Exact appeal/decision
  bindings and closed Upheld/Overturned/NeedsMoreInformation reason pairs fail
  closed on mismatch or replay conflict. Owner input authors no resolution fact;
  the original Rejected decision, Pending appeal and Private/Pending asset remain
  unchanged, with no UI, notification, route, persistence, network or storage
  implementation.
- Community Phase B now includes an exact-owner appeal-result projection bound
  to the complete resolution snapshot. It exposes only asset ID, revision,
  Upheld/Overturned/NeedsMoreInformation, safe reason, time and a closed next
  action. Reviewer/authorization data, internal IDs, owner statement and
  processing/delivery facts are excluded; Overturned explicitly awaits a
  separate trusted action. No UI, notification, route, persistence, network or
  storage implementation exists.
- Community Phase C now begins with a disabled exact-owner private Soundboard
  draft. It snapshots one to 64 unique opaque SoundClip references in canonical
  contiguous order, validates bounded trimmed NFC text, and applies exact
  optimistic revisions with deterministic replay/conflict behavior. It adds no
  playback, sharing, publication, route, database, network, storage or UI.
- New Soundboard mutations now require complete copied server-owned processed
  asset evidence. Every item binds an exact positive revision and must match the
  same owner, `SoundClip`, `Private` and `Pending` snapshot; missing, duplicate,
  stale, mixed-owner and non-audio evidence fails closed. Exact replay remains
  independent of later asset lookup and no delivery authority is introduced.
- Private Soundboard detail projection now requires an authenticated exact owner
  and a decision bound to the collection revision. Each ordered item is only
  `Available` when its current server snapshot still matches owner, SoundClip,
  revision and Private/Pending state; otherwise it is `Unavailable`. The result
  omits internal evidence and all playback/delivery authority.
- Private Soundboards now have a reversible exact-owner Active/Archived
  lifecycle using the shared optimistic revision. Archive/restore exact replay
  is deterministic, timestamps move forward, archived drafts cannot be edited
  or projected as details, and referenced SoundClip assets remain unchanged.
- A bounded exact-owner Soundboard index now snapshots one to 100 validated
  drafts, rejects mixed owners and duplicate IDs, and sorts newest first with a
  stable collection-ID tie-breaker. It exposes only collection ID, name,
  Active/Archived status and update time, with no item or media details.
- The disabled Phase C Soundboard contract slice passed a cross-contract closure
  audit. Save, server eligibility, current owner detail, archive/restore and
  owner index work coherently; archived drafts retain assets, reject edits and
  detail reads, remain index-visible, and restore without making stale asset
  revisions available. Every future feature flag remains false, while App and
  Agent each have zero Identity project references and zero Phase C runtime
  references. `docs/PHASE_C_SOUNDBOARD_STATUS.md` records the closed boundary.
- The documented release-readiness workflow was re-audited: `Build.ps1`,
  `Test.ps1`, and `Run-Phase1.ps1` all completed successfully; the App opened,
  the Agent started, and generated runtime/build files remained ignored under
  `.artifacts` with none tracked by Git.
- The IntegrationTests package lock was refreshed for its current App project
  reference. Locked-mode Restore also passed with package auditing disabled
  only for that offline verification run; normal scripts still keep auditing
  enabled and report the unavailable NuGet audit service.
- `Publish-Phase1.ps1` now creates a framework-dependent x64 bundle under
  `.artifacts/publish/phase1-x64`. The verified bundle contains 58 files
  (35,125,140 bytes), colocates the App and Agent, and refuses to publish while
  either development process is running so locked binaries fail clearly.
- The published App and Agent were launched from the bundle with a
  repository-local data root; UI Automation confirmed `Agent connected` and
  both executable paths resolved to the portable directory.
- Restore, Build, Test, and Publish keep `NU1900` visible but prevent only this
  unavailable vulnerability-audit service warning from becoming an error in
  projects that otherwise treat compiler warnings as errors.
- The future Community/media product architecture is now recorded without
  enabling runtime behavior: `AutomationProfile` and `CreatorProfile` are
  distinct, all eight future feature flags default to false, and stable media,
  collection, unresolved-reference, and camera-provider contracts are present.
- Community Platform, Authentication, Media Pipeline, Camera Effects,
  Moderation/Copyright, and Cloud Sync specifications were added. ADRs 0012-0018
  record the durable profile, authentication, storage, quarantine, camera, Snap
  research, and UGC moderation decisions.
- The validated Automation Composer preview lifecycle now owns the App
  submission coordinator's sole reviewed proposal. Replacement generation,
  prompt/key changes, invalid output, cancellation, failure and disposal clear
  stale transient state. Both production gates remain false and no submit
  control or media playback was enabled.
- An internal explicit approval view model now retains only the reviewed
  proposal ID and readiness state, submits that exact ID once, suppresses
  duplicate confirmation, ignores superseded results and maps failures to
  closed safe states. Both production gates remain false and no XAML control
  uses it yet.
- The existing Composer panel now contains a compact localized and accessible
  confirmation/status projection bound only to that tested model. It is
  visible only when both future gates are enabled; production still displays
  none of this Phase 2B surface.
- A real STA WPF binding audit now loads the App resources and Composer view.
  It proves production collapse, explicit test-host visibility, exact command
  binding and complete non-empty English/Persian approval resource parity
  without launching the Agent or enabling production behavior.
- Phase 2C began after explicit user approval with inert exact-monitor
  contracts. Core now validates a maximum of 16 current-session displays,
  physical-pixel virtual geometry, one primary display, effective DPI, opaque
  SHA-256-derived IDs and exact no-fallback targets. The Application discovery
  port is unregistered and `MultiMonitorAutomationEnabled` defaults false.
- The unregistered Windows monitor adapter now performs fresh bounded topology
  enumeration, correlates each current GDI display with its monitor interface,
  hashes normalized raw identity before it leaves the adapter and maps
  negative coordinates, work area, DPI and primary state into strict Core
  snapshots. It caches no native handles and performs no window operation.
- The next inert Phase 2C boundary defines PID-reuse-resistant launched process
  identity and exact top-level window selection. Only one visible, unowned,
  non-tool, non-cloaked window from that PID/start instant is eligible; zero
  and multiple matches fail closed. Requests have a 100 ms to 30 second timeout
  and candidates contain no window title or text.
- The unregistered Windows top-level discovery adapter now polls fresh bounded
  `EnumWindows` snapshots, rechecks exact process start time, never reads
  captions and returns random per-discovery tokens. Ambiguity returns
  immediately; timeout and cancellation are bounded; only the selected native
  handle may remain in a one-entry internal registry for a later placement
  slice.
- The inert placement boundary now requires a caller operation ID, ephemeral
  selected-window token, exact monitor ID, exact reviewed topology timestamp
  and a closed maximize/working-area/custom-bounds mode. Validation rejects
  stale topology, missing monitor and any custom physical-pixel rectangle that
  leaves the target working area before native code can run.
- The unregistered Windows placement adapter shares discovery's one-entry
  token registry, remains disabled by the production feature flag, consumes a
  token once, rechecks the native window, moves without activation or z-order
  changes and maximizes only after movement. Every validation/native failure is
  a closed result without Win32 detail; tests move no real window.
- The inert reviewed browser plan now binds one through four distinct exact
  monitors to normalized credential-free `HTTPS` destinations, records the
  exact reviewed topology timestamp and permits only closed sequential or
  parallel ordering. Construction rejects duplicate targets and validation
  stops on changed topology or a missing monitor. It launches nothing and
  remains outside runtime registration.
- A pure safe-preview builder now revalidates that exact topology and exposes
  only ordered monitor alias/friendly-name, normalized destination and closed
  ordering policy. Changed or missing topology returns no partial preview;
  raw device names, titles, handles and paths never enter the projection.
- The disabled browser-launch boundary now keeps an opaque reviewed application
  reference separate from the normalized destination, requires explicit
  new-window semantics and bounds launch/discovery to 100 ms through 30 seconds.
  Its closed result carries an exact PID/start-time receipt only on success.
  No Windows implementation or runtime registration exists.
- The unregistered single-step coordinator remains disabled through its public
  production constructor. Its enabled test seam compares security-relevant
  topology before launch and again before placement, then composes exact launch,
  one-window discovery and one-use placement. It ignores naturally different
  capture times but stops on ID, geometry, DPI or primary-state drift and every
  closed port failure.
- The unregistered Windows browser launcher remains false-gated before resource
  access. Its enabled test seam resolves an opaque Application reference,
  revalidates an existing local executable, admits only Chrome/Edge/Firefox,
  and sends `--new-window` plus normalized HTTPS destination as separate
  argument-list values without shell execution. Resolution is timeout-bounded;
  only an exact matching PID/start-time receipt succeeds.
- The former single selected-window slot is now a synchronized four-entry,
  30-second lease registry. Tokens are independently one-use, replay-resistant
  and pruned on access; a fifth token evicts only the oldest, and failed
  discovery no longer destroys unrelated leases. Native handles remain inside
  the Windows boundary.
- The production-disabled complete-plan coordinator now requires unique
  caller-owned launch/placement operation IDs for every exact reviewed step.
  Sequential execution preserves order and stops before later steps on failure;
  parallel execution is bounded by the four-step plan, cancels remaining work
  on the first failure, observes all tasks and reports results in reviewed
  order. It has no runtime registration.

## Incomplete or intentionally deferred

- Phase 2A has no enabled production UI or optional network
  provider yet. Its SQLite adapter, compiler and assignment coordinator,
  together with the Phase 2B media adapters, are intentionally not registered
  in App/Agent dependency injection, and the preview remains behind a disabled
  gate. The local workflow command is validated by Agent IPC, but its flag
  defaults false and no production caller, persistence or execution route is enabled.
- Phase 2C is complete only at its staged production-disabled boundary. Its
  services are unregistered, no Phase 2C UI or persistence is enabled, and no
  real multi-monitor browser/window execution has been manually accepted.
- After explicit user approval, a separate repository-local Phase 2C verifier
  now composes the otherwise-disabled seams only inside its process. Default
  invocation is preview-only; execution requires an explicit switch and stores
  no plan, browser path, monitor identity or result. App/Agent remain unchanged.
- Final visual polish, profile import/export or automatic app-based switching,
  plugins, network AI, and other Phase 2+ features are intentionally deferred.
- No operational Community account Backend, applied PostgreSQL schema, Google
  project, cloud account, object store, media worker, camera SDK/provider,
  WebView2 host, OBS integration, token, secret, upload or social UI is
  implemented or enabled. The disabled API process exposes health routes only.

## Remaining limitations and known issues

- Phase 1 is non-exclusive. A customized key can still perform its original
  foreground-application behavior in addition to its KeyDeck action. Reliable
  per-device suppression requires a separately reviewed Driver phase and is not
  implemented here. Hardware remapping to otherwise unused keys such as
  F13-F24 is the practical workaround when a keyboard supports it.
- Identical devices that expose no stable serial/container identity can remain
  ambiguous after unplug/replug; matching fails closed rather than silently
  selecting an unsafe device.
- NuGet's vulnerability-data endpoint was unavailable during the latest
  Restore. Restore still completed and the locked EF Core 10.0.10/Npgsql 10.0.3
  dependencies were restored, but Build reported 10 `NU1900` warnings because
  the audit data could not be refreshed.
- No Driver, certificate, privileged helper, or system-wide tool was created,
  built, installed, or tested.
- The disposable loopback acceptance used test-only `SSL Mode=Disable`; the
  separate Neon acceptance now proves the hardened factory's `VerifyFull`
  certificate-chain and DNS-hostname validation. Optional certificate
  revocation is not forced because Npgsql documents it as unavailable with
  some providers and certificate authorities.
- Profile/Layer automated and real-hardware acceptance are complete.

## Latest Build and Test result

Latest complete low-resource milestone executed from the repository root on
2026-07-24:

```powershell
.\tools\scripts\Invoke-RepoDotNet.ps1 restore KeyDeckStudio.sln --maxcpucount:1
.\tools\scripts\Invoke-RepoDotNet.ps1 build KeyDeckStudio.sln --no-restore --maxcpucount:1
# Each of the six test projects was then run sequentially with:
.\tools\scripts\Invoke-RepoDotNet.ps1 test --project <project> --no-build --no-restore --property:Platform=x64 -- --max-threads 1
```

- Restore: exit code 0; all projects up to date. NuGet vulnerability-audit
  service was unavailable and produced only `NU1900` warnings.
- Build: exit code 0; 0 errors; 10 `NU1900` warnings caused by that unavailable
  audit endpoint; no compiler or analyzer warning.
- Test: exit code 0 for every test project; 1220 total, 1220 passed, 0 failed,
  0 skipped. Counts: Core 135, Application 160, Windows 100, Agent 30,
  Integration 336 and Identity 459.
- Phase 2D disabled-host verification: the real-process loopback test passed
  and confirmed only generic health behavior; representative account routing
  remains absent.
- Phase 2D configuration verification: all 22 strict-loader cases passed,
  including unknown/runtime-owned keys, malformed values, partial references,
  unsafe origins and valid intent that remains blocked on runtime evidence.
- Phase 2D readiness/manifest verification: all 13 evidence-composition, 7
  bounded-reader and 9 exact-endpoint-manifest cases passed. The full
  real-process Integration suite, including the health-only API regression,
  also passed.
- Phase 2D persistence-model verification: all 6 exact metadata tests passed.
  Repository audit confirms the new project has no database provider,
  connection, migration, seed or App/Agent reference.
- Phase 2D persistence-intent verification: all 27 strict configuration cases
  and the full 220-test Integration suite passed. The loader remains
  unregistered and cannot receive or resolve a connection secret.
- Phase 2D reference-resolution verification: all 12 ownership, redaction,
  timeout, cancellation, late-result and closed-failure cases passed, followed
  by the full 232-test Integration suite.
- Phase 2D PostgreSQL migration verification: all 7 offline provider/migration
  cases and the full 239-test Integration suite passed. EF tooling reports no
  pending model change; no database was contacted.
- Phase 2D unopened-data-source verification: all 26 payload, security,
  redaction, disposal and no-network cases and the full 265-test Integration
  suite passed. No production registration or connection exists.
- Phase 2D create-or-link persistence verification: all 10 validation,
  decision, atomic-write, rollback, bound, revision and cancellation cases and
  the full 275-test Integration suite passed against the relational model. No
  deployment database was contacted.
- Phase 2D relational-read verification: all 9 exact lookup, stable ordering,
  bound, persisted-data validation and cancellation cases, the 10 writer
  regressions and the full 284-test Integration suite passed.
- Phase 2D unlink verification: all 7 atomic removal, ownership,
  recent-authentication, final-identity, validation and cancellation cases and
  the full 291-test Integration suite passed.
- Phase 2D refresh-rotation verification: all 8 atomic success, missing,
  family, expiry, idempotency, uniqueness, validation and cancellation cases
  and the successful full 299-test Integration rerun passed.
- Phase 2D authorization-code verification: all 7 exact consume, missing,
  redirect, PKCE, expiry, validation and cancellation cases and the full
  306-test Integration suite passed.
- Phase 2D family-revocation verification: all 7 atomic, idempotent, missing,
  invalid-timeline, oversize, validation and cancellation cases and the full
  313-test Integration suite passed.
- Phase 2D single-session logout verification: all 7 atomic, idempotent,
  missing, timeline, bound, validation and cancellation cases and the full
  320-test Integration suite passed.
- Phase 2D account-wide logout verification: all 8 multi-family, no-session,
  repeat, missing, timeline, bound, validation and cancellation cases and the
  full 328-test Integration suite passed.
- Phase 2D repository-composition verification: all 3 complete-interface,
  shared-state, null-factory and pre-cancellation cases and the full 331-test
  Integration suite passed.
- Phase 2D owned PostgreSQL composition verification: all 5 ownership,
  idempotent disposal, captured-use rejection, redaction and disposed-input
  cases and the full 336-test Integration suite passed without network access.
- Phase 2D real PostgreSQL acceptance (2026-07-26): the explicit test passed
  1/1 against a fresh disposable PostgreSQL 17 database. The normal
  Integration run remained isolated and passed 339/339 with the explicit test
  skipped by default. Its project build completed with 0 errors and only the
  known `NU1900` audit-endpoint warnings. The current normal cumulative suite
  is 1223 passing tests; Docker cleanup was verified.
- Phase 2D hardened TLS acceptance (2026-07-27): the explicit Neon test passed
  1/1 through the real `CommunityPostgreSqlDataSourceFactory`; migration,
  five-table schema, read/write, rollback, concurrency and cleanup all passed.
  The normal Integration suite then passed 339/339 with both external tests
  skipped by default. Build completed with 0 errors and only known `NU1900`
  audit-endpoint warnings. Connection credentials were never logged or stored.
- Phase 2D schema-readiness verification: all 9 exact migration, stale,
  unavailable, timeout, cancellation and bound cases passed. The complete
  normal Integration suite passed 348/348 with both external acceptance tests
  skipped by default. The current normal cumulative suite is 1232 passing
  tests.
- Phase 2D readiness-adapter verification: all 8 focused evidence, stale,
  unavailable, cancellation, lifetime and invalid-reference cases passed.
  The complete normal Integration suite passed 356/356 with both explicit
  external acceptance tests skipped by default. The current normal cumulative
  suite is 1240 passing tests.
- Phase 2D protected-reference coordinator verification: all 7 exact-binding,
  disposal, missing-resolution, timeout, cancellation and invalid-input cases
  passed. The complete normal Integration suite passed 363/363 with both
  explicit external acceptance tests skipped by default. The current normal
  cumulative suite is 1247 passing tests.
- Phase 2D Credential Manager resolver verification: all 8 namespace,
  kind-isolation, missing/invalid payload, cancellation, validation and real
  guaranteed-missing native-read cases passed. The complete normal Integration
  suite passed 371/371 with both explicit external acceptance tests skipped by
  default. The current normal cumulative suite is 1255 passing tests.
- Phase 2D owned repository-bootstrap verification: all 7 success, ownership,
  invalid-intent, unavailable/invalid secret, cancellation and timeout cases
  passed. The complete normal Integration suite passed 378/378 with both
  explicit external acceptance tests skipped by default. The current normal
  cumulative suite is 1262 passing tests.
- Phase 2D real Credential Manager/PostgreSQL acceptance (2026-07-27): the
  explicit test passed 1/1 against a fresh claimable Neon database through
  `VerifyFull`. Repository bootstrap, migration, exact schema evidence and both
  protected-reference claims passed. All three unique Credential Manager
  entries were absent afterward, the remote `public` schema was empty and the
  accidentally generated temporary ASP.NET development certificate was removed
  by exact thumbprint. The normal Integration suite passed 378/378 with all
  three external tests skipped by default.
- Acceptance limitation: the first URI-format parsing attempt stopped before
  credential creation but Npgsql included that first ephemeral connection URI
  in local runner output. It was never written to the repository, its database
  remained empty and the unclaimed environment expires automatically after
  72 hours. Parsing now normalizes the URI without passing it to an exception,
  and the successful retry emitted no connection material.
- Phase 2D protected-payload verification: all 20 signing-key, Google envelope,
  exact-reference, invalid-payload, disposal, timeout and schema cases passed.
  The real temporary Credential Manager/PostgreSQL acceptance passed 1/1 again
  with validated payloads and cleanup. The complete normal Integration suite
  passed 391/391 with three external tests skipped by default. The current
  normal cumulative suite is 1275 passing tests.
- Phase 2D ES256-handle verification: all 6 exact signature/verification,
  ownership, curve/payload rejection, bounds, destination and disposal cases
  passed; the combined cryptographic focused run passed 18/18. The complete
  normal Integration suite passed 397/397 with three external tests skipped by
  default. The current normal cumulative suite is 1281 passing tests.
- Phase 2D access-token verification: all 18 envelope-policy cases and all 11
  canonical codec cases pass. The expanded signer suite passes 7/7, including
  exact-width verification and tamper rejection. Restore and Build exit 0;
  Build has 0 errors and only 9 known `NU1900` audit-service warnings. The six
  normal test projects pass 1311/1311 with 3 explicit external cases skipped:
  Core 135, Application 160, Windows 100, Agent 30, Integration 409 and
  Identity 477.
- Phase 2D token-issuance admission verification: all 11 active-account,
  ownership, revocation, expiry-clamping, time/ID, option and signer cases pass.
  Build has 0 errors and 9 known `NU1900` warnings; the complete normal
  Integration suite passes 420/420 with 3 explicit external cases skipped.
  The current normal cumulative suite is 1322 passing tests.
- Phase 2D Google authorization-request verification: all 13 endpoint,
  parameter, redirect-origin, client-ID, state/nonce, PKCE and redaction cases
  pass. Build has 0 errors and 9 known `NU1900` warnings; the complete normal
  Integration suite passes 433/433 with 3 explicit external cases skipped.
  The current normal cumulative suite is 1335 passing tests.
- Phase 2D provider-attempt contract verification: all 26 validation,
  ownership, fixed-time match, expiry, replay, revision, redaction and port
  cases pass. Build has 0 errors and 10 known `NU1900` warnings; the complete
  Identity suite passes 503/503. The current normal cumulative suite is 1361
  passing tests.
- Phase 2D in-memory attempt-reference verification: all 12 concurrency,
  mismatch, cancellation, capacity, consume-before-take, short-destination,
  expiry, pruning, one-use and zeroization cases pass. Build has 0 errors and
  9 known `NU1900` warnings; the complete normal Integration suite passes
  445/445 with 3 explicit external cases skipped. The current normal cumulative
  suite is 1373 passing tests.
- Phase 2D Google callback/exchange-contract verification: all 23 exact
  code-or-error, state, error mapping, borrowed-secret, consumed-attempt,
  canonical-issuer, redaction and token-free result cases pass. Build has 0
  errors and 9 known `NU1900` warnings; the complete normal Integration suite
  passes 468/468 with 3 explicit external cases skipped. The current normal
  cumulative suite is 1396 passing tests.
- Phase 2D callback-coordinator verification: all 11 state-hashing, atomic
  consumption, one-use verifier, provider-error, concurrent-replay,
  cancellation, fake-exchange and secret-disposal cases pass. Build has 0
  errors and 9 known `NU1900` warnings; the complete normal Integration suite
  passes 479/479 with 3 explicit external cases skipped. The current normal
  cumulative suite is 1407 passing tests.
- Phase 2D token/JWKS-seam verification: all 20 bounded response, malformed
  input, fake transport, fake verifier, cancellation, redaction and disposal
  cases pass. Build has 0 errors and 9 known `NU1900` warnings; the complete
  normal Integration suite passes 499/499 with 3 explicit external cases
  skipped. The current normal cumulative suite is 1427 passing tests.
- Phase 2D local Google `RS256` verification: all 30 generated-key signature,
  JOSE, issuer, audience/`azp`, time, nonce, subject and malformed-JWKS cases
  pass. Build has 0 errors and 9 known `NU1900` warnings; the complete normal
  Integration suite passes 529/529 with 3 explicit external cases skipped. The
  current normal cumulative suite is 1457 passing tests.
- Phase 2D JWKS-cache verification: all 14 freshness, exact-expiry,
  single-flight, cancellation, clock-rollback, retry, malformed-source and
  cached-verifier cases pass. Build has 0 errors and 9 known `NU1900` warnings;
  the complete normal Integration suite passes 543/543 with 3 explicit external
  cases skipped. The current normal cumulative suite is 1471 passing tests.
- Phase 2D HTTPS JWKS-source verification: all 31 exact-request, status,
  redirect, final-URI, content, cache-control, overflow, timeout, cancellation
  and hardened-handler cases pass without a real request. Build has 0 errors
  and 9 known `NU1900` warnings; the complete normal Integration suite passes
  574/574 with 3 explicit external cases skipped. The current normal cumulative
  suite is 1502 passing tests.
- Phase 2D HTTPS token-endpoint verification: all 24 exact-form, protected
  registration, status, redirect/final-URI, content, overflow, timeout,
  cancellation, disposal and hardened-handler cases pass without a real
  request. Restore and Release Build exit 0; Build has 0 errors and 13
  `NU1900` warnings because the NuGet audit endpoint was unavailable. The six
  normal projects pass 1526/1526 with 3 explicit external cases skipped:
  Core 135, Application 160, Windows 100, Agent 30, Integration 598 and
  Identity 503.
- Phase 2D owned Google-exchange composition verification: all 6 generated-key
  end-to-end, JWKS-reuse, forged-signature, unavailable-source, ownership,
  construction-cleanup and disposal cases pass with fake HTTP only. Release
  Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. The
  complete normal Integration suite passes 604/604 with 3 explicit external
  cases skipped; the cumulative normal suite is 1532 passing tests.
- Phase 2D owned Google callback-flow verification: all 6 stored-attempt,
  wrong-state, replay, denial-without-network, pending-secret cleanup and
  disposed-flow cases pass through generated keys and fake HTTP. Release Build
  exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. The complete
  normal Integration suite passes 610/610 with 3 explicit external cases
  skipped; the cumulative normal suite is 1538 passing tests.
- Phase 2D Google callback-query verification: all 21 exact code/error,
  duplicate, unknown, wrong-case, null, empty, oversized, control,
  noncanonical-state and ambiguity cases pass. Release Build exits 0 with
  0 errors and 14 `NU1900` audit-endpoint warnings. The complete normal
  Integration suite passes 631/631 with 3 explicit external cases skipped; the
  cumulative normal suite is 1559 passing tests.
- Phase 2D server-owned callback-correlation verification: all 10 new focused
  cases pass, including exact and wrong references, expiry and zeroization,
  duplicate atomicity, cancellation, malformed-query recovery and replay.
  Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings.
  The complete normal Integration suite passes 641/641 with 3 explicit external
  cases skipped; the cumulative normal suite is 1569 passing tests.
- Phase 2D authorization-attempt preparation verification: all 13 new focused
  cases pass, covering exact CSPRNG derivation, atomic storage, private-value
  exclusion, redaction, disposal, invalid input, repeated entropy, entropy and
  clock failure, duplicate IDs, disposed state and generated-attempt callback
  completion through fake HTTP. Release Build exits 0 with 0 errors and 14
  `NU1900` audit-endpoint warnings. The complete normal Integration suite passes
  654/654 with 3 explicit external cases skipped; the cumulative normal suite is
  1582 passing tests.
- Phase 2D callback-cookie-policy verification: all 6 focused exact-write,
  exact-deletion, hostile-time, hostile-metadata, deletion-mutation and
  diagnostic-redaction cases pass; preparation alignment is also covered.
  Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings.
  The complete normal Integration suite passes 660/660 with 3 explicit external
  cases skipped; the cumulative normal suite is 1588 passing tests.
- Phase 2D callback-browser-response verification: all 6 focused outcome,
  no-store metadata, identity/provider exclusion, invalid-completion,
  hostile-mutation and mandatory-deletion cases pass. Release Build exits 0
  with 0 errors and 14 `NU1900` audit-endpoint warnings. The complete normal
  Integration suite passes 666/666 with 3 explicit external cases skipped; the
  cumulative normal suite is 1594 passing tests.
- Phase 2D callback-request-adapter verification: all 5 focused exact-forward,
  outer-bound, closed-failure, cancellation/ownership and diagnostic-redaction
  cases pass. Release Build exits 0 with 0 errors and 14 `NU1900`
  audit-endpoint warnings. The complete normal Integration suite passes 671/671
  with 3 explicit external cases skipped; the cumulative normal suite is 1599
  passing tests.
- Phase 2D callback-response-writer verification: all 7 focused outcome/order,
  invalid-descriptor, pre-cancellation, header-failure, body-failure and
  single-deletion cases pass. Release Build exits 0 with 0 errors and 14
  `NU1900` audit-endpoint warnings. The complete normal Integration suite passes
  678/678 with 3 explicit external cases skipped; the cumulative normal suite is
  1606 passing tests.
- Phase 2D fake callback-host-coordinator verification: all 5 focused
  end-to-end order, invalid-input, pre-cancellation, flow-cancellation,
  ownership and sink-failure cases pass. Release Build exits 0 with 0 errors and
  14 `NU1900` audit-endpoint warnings. The complete normal Integration suite
  passes 683/683 with 3 explicit external cases skipped; the cumulative normal
  suite is 1611 passing tests.
- Phase 2D owned authorization-host verification: both complete
  prepare-to-callback-to-response and disposed-host cases pass inside the 20
  focused composition cases. Release Build exits 0 with 0 errors and 14
  `NU1900` audit-endpoint warnings. The complete normal Integration suite passes
  685/685 with 3 explicit external cases skipped; the cumulative normal suite is
  1613 passing tests.
- Phase 2D ASP.NET callback-adapter verification: all 13 exact request,
  rejection, no-body-read, owned-secret, response and deletion cases pass over
  `DefaultHttpContext`. Release Build exits 0 with 0 errors and 14 `NU1900`
  audit-endpoint warnings. The complete normal Integration suite passes
  698/698 with 3 explicit external cases skipped; the cumulative normal suite
  is 1626 passing tests. No route or host registration is present.
- Phase 2D owned ASP.NET authorization-host verification: all 20 focused
  composition cases pass, including complete generated-key callback, generic
  invalid request and cancellation with no output. Release Build exits 0 with
  0 errors and 14 `NU1900` audit-endpoint warnings. The complete normal
  Integration suite passes 701/701 with 3 explicit external cases skipped; the
  cumulative normal suite is 1629 passing tests.
- Phase 2D ASP.NET authorization-start verification: all 4 exact redirect,
  cookie, cancellation, hostile-endpoint and disposal cases pass. Release Build
  exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. The complete
  normal Integration suite passes 705/705 with 3 explicit external cases
  skipped; the cumulative normal suite is 1633 passing tests.
- Phase 2D composed ASP.NET authorization-start verification: all 27 focused
  host-composition cases pass, including exact start, closed preparation
  failure, cancellation and disposal. Release Build exits 0 with 0 errors and
  14 `NU1900` audit-endpoint warnings. The complete normal Integration suite
  passes 709/709 with 3 explicit external cases skipped; the cumulative normal
  suite is 1637 passing tests.
- Final disabled-host isolation audit: every new ASP.NET type is `internal`;
  repository search finds no reference from the Community API composition root,
  App, or Agent. `Program.cs` still maps only `/health/live`,
  `/health/ready`, and `/v1/capabilities`; no Identity or Google route exists.
- Phase 2D Guest Mode verification: all 23 local-access, remote-denial,
  independent-gate, ownership, lifecycle and malformed-evidence cases pass.
  Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings.
  The complete Identity suite passes 526/526; the cumulative normal suite is
  1660 passing tests.
- Phase 2D email-contract verification: all 27 canonical-address, opaque-port,
  secret-bound, credential/recovery, prerequisite and generic-result cases
  pass. Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint
  warnings. The complete Identity suite passes 553/553; the cumulative normal
  suite is 1687 passing tests.
- Phase 2D email-transition verification: all 11 registration, collision,
  replay, proof, expiry, purpose, ownership, revision, verification, recovery
  and generic-result cases pass. Release Build exits 0 with 0 errors and 14
  `NU1900` audit-endpoint warnings. The complete Identity suite passes 564/564;
  the cumulative normal suite is 1698 passing tests.
- Phase 2D atomic email-repository verification: all 9 concurrency, collision,
  canonical lookup, active-proof, replay, invalid-proof, stale-revision,
  password-replacement and cancellation cases pass. Release Build exits 0 with
  0 errors and 13 `NU1900` audit-endpoint warnings. The complete Identity suite
  passes 573/573;
  the cumulative normal suite is 1707 passing tests.
- Phase 2D email sign-in verification: all 13 success, enumeration-resistance,
  verification, account-state, ownership, readiness, failure, persisted-state,
  cancellation and secret-disposal cases pass. Release Build exits 0 with 0
  errors and 14 `NU1900` audit-endpoint warnings. The complete Identity suite
  passes 586/586; the cumulative normal suite is 1720 passing tests.
- Phase 2D atomic registration verification: all 9 success, replay, concurrent
  address-race, readiness, hasher failure, atomic rollback, cancellation,
  disposal and ownership cases pass. Release Build exits 0 with 0 errors and
  14 `NU1900` audit-endpoint warnings. The complete Identity suite passes
  595/595; the cumulative normal suite is 1729 passing tests.
- Phase 2D verification-proof preparation: all 9 success, no-op parity,
  readiness, hashing, active-proof, delivery, commit, cancellation, rollback
  and disposal cases pass. Release Build exits 0 with 0 errors and 14 `NU1900`
  audit-endpoint warnings. The complete Identity suite passes 604/604; the
  cumulative normal suite is 1738 passing tests.
- Phase 2D verification completion: all 8 exact success, concurrency, replay,
  generic-failure parity, readiness, hash failure, validation, cancellation and
  disposal cases pass. Release Build exits 0 with 0 errors and 14 `NU1900`
  audit-endpoint warnings. The complete Identity suite passes 612/612; the
  cumulative normal suite is 1746 passing tests.
- Phase 2D password-recovery verification: all 14 preparation, verified-owner,
  no-op parity, purpose, active-proof, rollback, replacement, concurrency,
  replay, generic-failure, readiness, cancellation and disposal cases pass.
  Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings.
  The complete Identity suite passes 626/626; the cumulative normal suite is
  1760 passing tests.
- Phase 2D staged password-lease verification: all 20 affected registration and
  recovery cases pass, including 4 new commit, rollback, readiness,
  cancellation and dual-secret disposal cases. Release Build exits 0 with 0
  errors and 14 `NU1900` audit-endpoint warnings. The complete Identity suite
  passes 630/630; the cumulative normal suite is 1764 passing tests.
- Phase 2C isolation audit: repository search found the new adapters and
  coordinators only at their definitions/tests and false-default gate reads;
  no App/Agent composition-root registration exists, and
  `MultiMonitorAutomationEnabled` remains false.
- Post-change low-resource verification: the IntegrationTests project built
  with one MSBuild worker, 0 errors and only three `NU1900` audit warnings; the
  new real-process workflow-gate test passed alone in 6.160 seconds.
- Latest low-resource verification: the coordinator's 12 focused tests, 36 IPC
  contract tests and 23 Agent-handler tests all passed. Each affected project
  built with one MSBuild worker, 0 errors and only the existing `NU1900`
  vulnerability-endpoint warnings.
- Preview-lifecycle verification: the IntegrationTests project built with one
  MSBuild worker, 0 errors and four existing `NU1900` audit-endpoint warnings;
  all 8 focused preview lifecycle tests passed.
- Approval-model verification: the same project built with one MSBuild worker,
  0 errors and three existing `NU1900` warnings; all 4 approval and all 8
  preview lifecycle tests passed.
- Double-gated UI verification: WPF XAML compiled successfully with one MSBuild
  worker, 0 errors and four existing `NU1900` warnings; the same 12 focused
  approval/preview tests passed.
- App-level binding audit: the IntegrationTests project built with one MSBuild
  worker, 0 errors and three existing `NU1900` warnings; its focused STA WPF
  test passed.
- Phase 2C contract verification: Core tests built with one worker, 0 errors
  and one existing `NU1900` warning; Application built with 0 warnings/errors;
  all 8 monitor-contract and 10 future-feature focused tests passed.
- Windows monitor adapter verification: WindowsTests built with one worker,
  0 errors and two existing `NU1900` warnings; all 5 deterministic discovery,
  identity, topology-refresh, cancellation and fail-closed tests passed.
- Window-selection contract verification: CoreTests built with one worker,
  0 errors and one existing `NU1900` warning; Application built cleanly; all 11
  exact-owner, PID-reuse, eligibility, ambiguity, timeout and token tests passed.
- Windows window-discovery verification: WindowsTests built with one worker,
  0 errors and two existing `NU1900` warnings; all 5 polling, timeout,
  cancellation, ambiguity, eligibility and ephemeral-token tests passed.
- Placement-contract verification: CoreTests built with one worker, 0 errors
  and one existing `NU1900` warning; all 7 mode, topology, missing-monitor and
  geometry-boundary tests passed.
- Windows placement verification: WindowsTests built with one worker, 0 errors
  and two existing `NU1900` warnings; all 8 gate, one-use token, call-order,
  cancellation, stale-topology and native-failure tests plus all 5 discovery
  regressions passed.
- Multi-monitor browser-plan verification: CoreTests built successfully; all
  11 URL normalization, bounds, uniqueness, ordering and exact-topology tests
  passed. The only warning was the existing `NU1900` audit-endpoint warning.
- Multi-monitor safe-preview verification: all 3 focused preview tests and all
  11 browser-plan regressions passed; only the existing `NU1900` warning was
  reported.
- Browser-launch contract verification: all 16 focused validation/closed-result
  tests passed. Application then built with 0 warnings and 0 errors; CoreTests
  reported only the existing `NU1900` audit-endpoint warning.
- Single-step coordinator verification: all 9 focused production-gate,
  fresh-topology, launch, ambiguity, placement and request-bound tests passed
  using fakes; only the existing `NU1900` audit-endpoint warning was reported.
- Windows browser-launcher verification: all 12 focused gate, allowlist,
  separate-argument, resolution, timeout, cancellation and process-identity
  tests passed using fakes. WindowsTests reported only the two existing
  `NU1900` audit-endpoint warnings; no browser was launched.
- Window-token lease verification: all 3 new capacity/expiry/replay tests plus
  all 5 discovery and 8 placement regressions passed (16 total due overlapping
  focused selection). Only the two existing `NU1900` warnings were reported.
- Complete-plan coordinator verification: all 6 focused production-gate,
  operation-mapping, sequential order/stop and parallel concurrency/cancellation
  tests plus all 9 single-step regressions passed (15 total). Only the existing
  `NU1900` warning was reported.
- Manual-verifier preview: the verifier built with 0 errors, found
  `chrome.exe`, enumerated one active `Generic PnP Monitor`, rendered its safe
  parallel preview and confirmed that no browser/window was changed. A
  multi-monitor execution check requires a second active display.
- Verifier regression: all 4 option/explicit-execution parsing tests and the
  complete 100-test Windows suite passed. The solution Build includes the
  verifier and completed with 0 errors and 10 known `NU1900` warnings.
- Real Phase 2C single-monitor evidence: the explicit sequential verifier
  execution exited 0. The user confirmed that a new Chrome window opened and
  was maximized on the active display. This proves the real launch, exact
  window-discovery and placement path for one monitor. The user has no second
  monitor, so parallel multi-monitor placement remains honestly unaccepted.
- Publish: exit code 0; the portable App started its colocated Agent, reached
  connected state, opened all three pages, and App/Agent exited cleanly without
  elevation or injected keyboard input.

## Continue exactly from here

Phase 1 remains accepted, the reviewed website-action slice is complete, and
local Profile/Layer support is complete through persistence, runtime and UI. The
new proposal, preview, approval, persistence and compiler boundaries are
complete. The controlled Phase 2B audio and video import/catalog slices are also
complete and remain unregistered. The media-preview preparation boundary is
also complete without playback. Phase 1 audio playback already existed, and the
new gated opaque-reference video action/host and bounded audio-completion wait
are complete. Sequential stop-on-failure automation already existed and now
covers these actions, so do not duplicate that roadmap item. The inert bounded
playlist aggregate and unregistered strict SQLite adapter are complete. The
self-versioned, default-disabled Agent command contract, strict domain mapper,
Agent-owned workflow service, real-process production-gate regression and
disabled App submission coordinator, exact validated-preview lifecycle wiring,
explicit approval model, double-gated localized Composer control and App-level
binding audit are also complete while preserving protocol v9. The complete
low-resource milestone has 0 Build errors and 1003/1003 passing tests. Phase 2A
and Phase 2B are closed at their production-disabled boundary. Explicit user
approval started Phase 2C. Exact monitor contracts and the unregistered
Windows discovery adapter, inert exact launched-window selection and
unregistered bounded Win32 polling, inert placement validation and the
production-disabled one-use Windows placement adapter, inert reviewed
per-monitor browser plan and title/path-free safe preview are complete.
The path-free browser-launch contract and production-disabled single-step
coordinator and unregistered false-gated Windows browser launcher are complete.
The bounded four-entry expiring token registry and complete sequential/parallel
runner are also complete. Phase 2C is now closed at its
production-disabled/unregistered boundary with a clean 1003-test milestone.
Do not enable or manually exercise it without a new explicit user decision.
Phase 2D Authentication began after explicit user approval. Its first executable
slice is the health-only disabled `KeyDeckStudio.Community.Api`; continue with
small fail-closed server boundaries and keep all account/token/provider/database
routes absent until their individual prerequisites and tests exist. The
atomic email credential repository port and its in-memory concurrency proof are
complete. The unregistered email sign-in coordinator and atomic
account-plus-email registration boundary are also complete. Continue with a
bounded verification-completion coordinator over an owned presented token,
fake hashing and the atomic credential repository is complete. Continue by
adding a staged opaque password-credential lease with fake commit/rollback
semantics is complete and both registration and recovery use it. Continue with
the provider-neutral authenticated-session bootstrap is complete. It requires
an exact active-account snapshot, independent session/family/record IDs,
bounded nested expiry and pre-hashed refresh metadata; its fake atomic writer
creates both records or neither. All 12 focused cases and the complete 642-test
Identity suite pass. Release Build exits 0 with 0 errors and 14 known `NU1900`
audit-endpoint warnings. Continue with an owned refresh-credential bootstrap
lease that exposes raw credential bytes only through a disposable owner,
supplies the pre-hashed material, and commits only after the atomic session
write. Use fake-only lease/writer implementations; add no credential generator
implementation, persistence, route, runtime registration or UI. That owned
lease is complete: raw refresh bytes transfer only after `Created` or exact
`AlreadyApplied`, and rejection, failure, cancellation and disposal clear them.
All 11 focused cases and the complete 653-test Identity suite pass. Release
Build exits 0 with 0 errors and 14 known `NU1900` audit-endpoint warnings.
Continue with a narrow unregistered PostgreSQL implementation of the atomic
session-bootstrap writer over the existing account/session/refresh tables.
Require a serializable transaction, exact active-account snapshot, zero
partial writes, exact replay and collision rejection. Add no migration, route,
runtime registration or UI. That writer is complete and remains unregistered.
Its serializable transaction revalidates the exact active account, rejects
session/family/record/hash collisions and the 64-session bound, and writes both
revision-zero rows or neither. All 9 focused relational cases pass. The
complete Integration suite passes 718 tests with 3 explicit external cases
skipped. Release Build exits 0 with 0 errors and 13 known `NU1900`
audit-endpoint warnings. Continue by composing the owned session bootstrap and
short-lived access-token issuance behind fake-only ports, with exact ownership
and cleanup on every failure. Do not register a route or add UI. That owned
token-pair coordinator is complete. It validates an access-token lease against
the exact proposed account/session, transfers both credentials only after the
atomic writer succeeds, and clears both on every earlier failure or final
disposal. All 10 focused cases and the complete 663-test Identity suite pass.
Release Build exits 0 with 0 errors and 14 known `NU1900` audit-endpoint
warnings. Continue with an unregistered adapter from the existing canonical
`CommunityAccessTokenIssuanceCoordinator` into the owned access-token lease,
using generated fake signing keys only. Add no route, runtime registration,
response serialization or UI. That adapter is complete. It requires exact
account security state, reuses canonical ES256 admission/signing, transfers the
compact token into clearable owned bytes and preserves the signed/session
expiry bound. All 6 focused cases pass. The complete Integration suite passes
724 tests with 3 explicit external cases skipped. Release Build exits 0 with 0
errors and 13 known `NU1900` audit-endpoint warnings. Continue with a narrow
unregistered PostgreSQL account-security-state reader for this adapter. Add no
route, runtime registration, response serialization or UI. That reader is
complete. Its port remains in Identity to preserve dependency direction; the
EF adapter performs one exact no-tracking lookup and revalidates persisted
security state. All 4 new reader cases and all 6 issuer-adapter cases pass. The
complete Integration suite passes 728 tests with 3 explicit external cases
skipped. Release Build exits 0 with 0 errors and 13 known `NU1900`
audit-endpoint warnings. Continue by exposing the session-bootstrap writer and
security-state reader only through the existing owned, unregistered repository
composition. Add no route, runtime registration or UI.
Those lifetime-bound seams are complete. The owned repository composition now
constructs both adapters over its single context factory; direct and captured
use after disposal fails before any connection. All 6 composition cases pass.
The complete Integration suite passes 729 tests with 3 explicit external cases
skipped. Release Build exits 0 with 0 errors and 13 known `NU1900`
audit-endpoint warnings. Continue with a CSPRNG refresh-credential lease factory
over a non-exporting keyed-hash handle, using generated fake key material only.
Add no secret-store registration, route, response serialization or UI. That
factory is complete. It creates 48-byte CSPRNG credentials, independent
session/family/record IDs and only a keyed HMAC-SHA256 persistence value under
a non-exporting 32-byte handle. Disposal and finalization clear raw/key
material. All 10 focused cases pass. The complete Integration suite passes 739
tests with 3 explicit external cases skipped. Release Build exits 0 with 0
errors and 13 known `NU1900` audit-endpoint warnings. Continue with an owned
unregistered composition of the refresh factory, canonical access issuer,
token-pair coordinator and lifetime-bound repository seams using generated
keys only. Add no protected-reference resolution, route, runtime registration,
response serialization or UI.
That owned composition is complete and remains internal and unregistered. It
owns the repository plus both signing/hash handles, serializes creation against
disposal, and transfers the exact valid ES256 access token and CSPRNG refresh
credential only after the atomic session write. The canonical issuance result
now carries its exact signed expiry so the owned adapter does not duplicate
clock calculations. All 10 new composition cases plus the 11 issuance and 6
owned-adapter regressions pass. No protected reference, route, runtime
registration, response serialization or UI was added. The complete normal
Integration suite passes 749 tests with 3 explicit external cases skipped; the
cumulative normal suite is 1837 passing tests. Restore and Release Build exit
0; Build has 0 errors and 13 `NU1900` warnings because the NuGet audit endpoint
is unavailable.
The next protected-key builder is also complete and unregistered. It resolves
distinct signing and refresh-hash references through the existing bounded
resolver, imports only exact P-256 PKCS#8 and 32-byte HMAC payloads, disposes
resolved secrets immediately, and releases the unopened repository plus every
partial handle on failure or cancellation. All 10 generated-payload cases pass.
No production reference, route, runtime registration, response serialization
or UI was added.
The complete normal Integration suite now passes 759 tests with 3 explicit
external cases skipped; the cumulative normal suite is 1847 passing tests.
Release Build exits 0 with 0 errors and 13 `NU1900` warnings because the NuGet
audit endpoint is unavailable.
The provider-neutral owned sign-in completion boundary is complete. It accepts
only a validated active account lease, calls the token-pair service once,
transfers only a complete bounded pair and disposes the account lease on
success, failure or cancellation. All 12 fake-only cases pass. The Community
token service implements the new internal port, but no authentication flow,
route, registration, response serialization or UI reaches it.
The complete Identity suite passes 675/675 and the cumulative normal suite is
1859 passing tests. Release Build exits 0 with 0 errors and 14 `NU1900`
warnings from the unavailable NuGet audit endpoint, including one temporary
WPF build project.
Owned account-lease adapters for accepted email and external-identity results
are complete. Email performs a fresh exact active-account read; external
identity validates the accepted account/link snapshot. All 15 fake-only cases
pass, with generic null failure and exact disposal. No runtime path uses them.
The complete Identity suite passes 690/690 and the cumulative normal suite is
1874 passing tests. Release Build exits 0 with 0 errors and 14 known `NU1900`
audit-endpoint warnings.
The unified email/external sign-in completion coordinator is complete. Both
accepted paths now use the same owned account-to-token boundary, while every
rejection or dependency failure remains one generic failure. All 11 fake-only
cases pass. No runtime path, route, serialization or UI was added.
The complete Identity suite passes 701/701 and the cumulative normal suite is
1885 passing tests. Release Build exits 0 with 0 errors and 14 known `NU1900`
audit-endpoint warnings.
The disabled authenticated sign-in composition now joins that common
email/external coordinator to the owned token service and the same
repository-backed email reader. One lifetime owns the unopened repository,
ES256 signing key, refresh-hash key and token service; full completion is
serialized against disposal. All 8 generated-key and fake-authentication cases
pass without adding a route, runtime registration, response serialization or
UI. The complete normal Integration suite passes 767 tests with 3 explicit
external cases skipped; the cumulative normal suite is 1893 passing tests.
Release Build exits 0 with 0 errors and 27 known `NU1900` audit-endpoint
warnings.
The protected-reference authenticated sign-in builder is complete. It captures
the repository-backed email reader before ownership transfer and reuses the
bounded distinct signing/refresh-hash key builder to return one higher-level
owned composition. Operational failure and cancellation release the unopened
repository plus all partial secrets, keys and compositions; invalid programmer
input transfers no ownership. All 8 generated-payload and fake-authentication
cases pass. The complete normal Integration suite passes 775 tests with 3
explicit external cases skipped; the cumulative normal suite is 1901 passing
tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings. No route, runtime registration, response serialization
or UI was added.
The internal three-reference authenticated sign-in bootstrap is complete. It
validates the persistence intent, pairwise-distinct connection/signing/
refresh-hash references and independent timeouts before any resolution. It then
composes the existing unopened repository bootstrap with the protected-key
sign-in builder in exact connection-signing-refresh order. All 13
generated-payload and fake-authentication cases pass, including every staged
cleanup and key-stage cancellation. The complete normal Integration suite
passes 788 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1914 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings. No connection was opened and no route, runtime
registration, response serialization or UI was added.
The internal verified external-identity sign-in coordinator is complete. It
reads an existing exact link and fresh active account before atomic
create-or-link, while new identities receive two independent fake-sourced opaque
IDs. Only a complete exact `Allowed` or `AlreadyLinked` repository result reaches
the common owned sign-in composition; malformed successes and all closed
failures remain generic. All 13 fake-only cases pass. The complete normal
Integration suite passes 801 tests with 3 explicit external cases skipped; the
cumulative normal suite is 1927 passing tests. Release Build exits 0 with 0
errors and 26 known `NU1900` audit-endpoint warnings. No Google host, route,
runtime registration, response serialization or UI was added.
The owned Google callback-to-sign-in composition is complete. One serialized
lifetime now covers callback verification, exact external create-or-link,
authenticated token completion and disposal. Only a well-formed `Verified`
result advances; cancelled, failed, malformed, replayed and exceptional results
remain generic and token-free. All 10 fake-only ownership and behavior cases
pass. The complete normal Integration suite passes 811 tests with 3 explicit
external cases skipped; the cumulative normal suite is 1937 passing tests.
Release Build exits 0 with 0 errors and 26 known `NU1900` audit-endpoint
warnings. No decoded-query host, ASP.NET wiring, route, runtime registration,
response serialization or UI was added.
The owned Google callback-to-sign-in composition now also accepts decoded query
input through the existing server-owned correlation resolver and strict parser.
The borrowed correlation reference is forwarded exactly and is never copied,
retained or disposed by the higher composition. Five new fake-only cases cover
forwarding, closed results, replay, failure and cancellation; all 15 focused
composition cases pass. The complete normal Integration suite passes 816 tests
with 3 explicit external cases skipped; the cumulative normal suite is 1942
passing tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings. No request adapter, ASP.NET wiring, route, runtime
registration, response serialization or UI was added.
The internal authenticated Google callback request adapter is complete. It
shares the exact established outer-bound policy with the browser-metadata
adapter before invoking decoded-query sign-in, transfers the owned
authentication result unchanged and leaves the correlation reference borrowed.
Invalid input and dependency failures remain generic and token-free while
caller cancellation propagates. All 24 focused adapter/composition cases pass.
The complete normal Integration suite passes 820 tests with 3 explicit external
cases skipped; the cumulative normal suite is 1946 passing tests. Release Build
exits 0 with 0 errors and 27 known `NU1900` audit-endpoint warnings. No ASP.NET
host wiring, route, runtime registration, response serialization or UI was
added.
The owned authenticated Google callback request composition is complete. One
operation gate now covers bounded request adaptation, decoded callback
verification, external sign-in and disposal. It clears both retained references
before exact async release, remains closed after disposal failure, transfers
owned results unchanged and leaves correlation references borrowed. Seven
fake-only cases cover forwarding, rejection, cancellation, active-operation
serialization, exact and exceptional disposal and redacted diagnostics. All 26
focused adapter/composition cases pass. The complete normal Integration suite
passes 827 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1953 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings. No ASP.NET host wiring, route, runtime
registration, response serialization or UI was added.
The protected-reference authenticated Google callback request bootstrap is
complete. It accepts one owned callback flow, reuses the existing three-reference
sign-in bootstrap and carries only a lifetime-bound borrowed repository port
into external create-or-link construction. Success transfers callback,
repository and both generated keys into the final owned request composition;
failure, validation exceptions and cancellation release the callback plus every
partial secret, key, repository and data-source handle. Seven generated-payload
and fake-callback cases pass, and all 27 focused bootstrap/composition cases
pass. The complete normal Integration suite passes 834 tests with 3 explicit
external cases skipped; the cumulative normal suite is 1960 passing tests.
Release Build exits 0 with 0 errors and 26 known `NU1900` audit-endpoint
warnings. No ASP.NET host wiring, route, runtime registration, response
serialization or UI was added.
The internal four-reference authenticated Google callback request builder is
complete. It validates distinct registration, connection, signing and
refresh-hash references before construction, owns both injected fixed-endpoint
handlers and delegates all existing independent timeout and protected-resolution
policies to their reviewed boundaries. Success transfers every handler,
callback state, repository and generated key into the final composition; all
failure and cancellation stages release them exactly. Nine generated-key and
fake-HTTP cases pass, and all 43 focused builder/bootstrap/exchange cases pass.
The complete normal Integration suite passes 843 tests with 3 explicit external
cases skipped; the cumulative normal suite is 1969 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings. No real
network request, ASP.NET host wiring, route, runtime registration, response
serialization or UI was added.
The owned Google preparation-and-authenticated-callback composition is complete.
One shared callback-flow lifetime now supports deterministic authorization
attempt preparation and bounded authenticated callback completion under a
single outer operation/disposal gate. The preparation port is borrowed from the
nested owned flow and cleared before disposal; browser and correlation
references transfer to the caller unchanged. Eight fake-flow cases cover both
entries, mutual exclusion, cancellation, disposal waiting, exact and
exceptional disposal and redacted diagnostics. The four-reference generated-key
case also performs real deterministic preparation over fake HTTP with zero
network requests. All 32 focused composition/builder cases pass. The complete
normal Integration suite passes 851 tests with 3 explicit external cases
skipped; the cumulative normal suite is 1977 passing tests. Release Build exits
0 with 0 errors and 26 known `NU1900` audit-endpoint warnings. One unrelated
schema-readiness case timed out once during the first full run, then passed 9/9
in isolation and the repeated full suite passed. No ASP.NET host wiring, route,
runtime registration, response serialization or UI was added.
The framework-neutral bounded Google authorization-preparation request adapter
is complete. It requires all four inputs and reuses the exact existing public
HTTPS origin, Google client-ID, explicit-port HTTP loopback redirect and
current-version S256 PKCE policies before invoking preparation. Invalid input
and dependency failure return one generic missing result; cancellation
propagates and the caller retains exact ownership of the browser correlation
reference. Five fake-only cases pass, and all 24 focused
adapter/preparer/composition cases pass. The complete normal Integration suite
passes 856 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1982 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings. No ASP.NET host wiring, route, runtime
registration, response serialization or UI was added.
The final owned Google preparation-and-authenticated-callback composition now
retains that bounded adapter instead of a raw preparation port. Both
construction paths wrap the same borrowed shared flow, while the existing gate
continues to serialize preparation, callback completion and disposal. Invalid
input stops before the shared flow, dependency failure remains one generic
missing result, cancellation propagates and browser-reference ownership still
transfers unchanged. The composition suite now passes 10/10 cases and all 24
focused adapter/composition/builder cases pass. The complete normal Integration
suite passes 858 tests with 3 explicit external cases skipped; the cumulative
normal suite is 1984 passing tests. Release Build exits 0 with 0 errors and 26
known `NU1900` audit-endpoint warnings. No ASP.NET host wiring, route, runtime
registration, response serialization or UI was added.
The internal Google preparation-to-authenticated-callback foundation closure
audit is complete. A generated-key, fake-HTTP builder regression prepares a
real attempt, completes provider denial and replays the same correlation through
one final composition. Both outcomes are generic and token-free, correlation is
single-use, both handlers receive zero requests and the repository path is
never reached. The preparation result retains exact ownership of the browser
reference. Isolation searches confirm the builder and final composition have no
production consumer, App and Agent do not reference Community API or Google UI,
and `Program.cs` still contains only liveness, readiness and disabled-capability
routes with no Google registration or authenticated response serialization.
The builder suite passes 10/10 cases. The complete normal Integration suite
passes 859 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1985 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings. One unrelated local-video tamper case failed
once, then passed 5/5 in isolation and the repeated full suite passed. This is
the stable disabled boundary; runtime activation requires a new explicit
reviewed decision.
The first post-closure runtime-activation decision is now recorded in ADR 0189.
Direct activation remains rejected: the host uses the always-unavailable
readiness source, its exact endpoint manifest permits only three disabled-host
GET routes, the listener is HTTP loopback-only, and no single non-secret
configuration supplies the final builder's distinct registration, connection,
signing and refresh-hash references plus timeout bounds. Runtime lifetime
ownership, public HTTPS termination, abuse admission and an authenticated
response contract are also intentionally undecided. No production code, route,
registration, serialization, listener or UI changed. The next permitted step
is only a strict disabled activation-intent configuration contract that remains
unconsumed by `Program.cs`. All 66 focused configuration, readiness,
endpoint-manifest and disabled-host process cases pass. Release Build exits 0
with 0 errors and 26 known `NU1900` audit-endpoint warnings.
The strict disabled Google authenticated-runtime activation intent is complete.
Its independent version-one section carries four complete pairwise-distinct
protected references and all five required timeout bounds, while absent input
remains valid and disabled. Unknown, missing, partial, sensitive, malformed,
duplicate or out-of-range settings fail to one disabled result. Diagnostics
redact every reference and timeout; no reference is resolved and no secret is
stored. The public record also revalidates its configured projection. All 38
focused cases pass. The complete normal Integration suite passes 897 tests with
3 explicit external cases skipped; the cumulative normal suite is 2023 passing
tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings. Search confirms `Program.cs`, App and Agent do
not consume the new contract, and no route, registration, response
serialization, listener change or UI was added.
The pure internal Google runtime activation-admission policy is complete. It
aligns all four identity capability flags, the non-loopback public HTTPS origin,
valid PostgreSQL persistence intent and the configured activation intent before
returning an internal plan. Provider, signing and connection references must
match exactly; malformed or mismatched input returns one singleton disabled
plan. Repository and migration readiness remain separate runtime evidence.
Sixteen new cases pass, and combined intent/admission coverage is 54/54. The
complete normal Integration suite passes 913 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2039 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings. The policy
has no production consumer, resolves nothing and adds no route, registration,
serialization, listener change or UI.
The disabled activation intent now contains every non-secret final-builder
value. Schema version two requires the exact Google client ID plus access-token
issuer, audience and signing-key ID; incomplete unconsumed version one is
explicitly rejected. Google registration and canonical access-token validators
are reused, and protected references retain the independent identity contract
version. The admissible plan carries exact validated builder values while
diagnostics redact them. Ten additional cases bring combined intent/admission
coverage to 64/64, and all 75 focused intent/admission/access-token cases pass.
The complete normal Integration suite passes 923 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2049 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings. The schema
remains unconsumed and adds no runtime construction, route, registration,
serialization, listener change or UI.
The internal unregistered Google runtime plan bootstrap is complete with 6
generated-key and fake-HTTP cases. It rejects disabled or incomplete plans
before protected-reference resolution, disposes both explicitly owned handlers,
delegates the exact admitted plan values to the existing final four-reference
builder, and transfers only one complete owned composition. Downstream failure
and cancellation retain the builder's exact secret, repository, key and handler
cleanup. The three focused plan/admission/builder suites pass 32/32. The
complete normal Integration suite passes 929 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2055 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings. Search
confirms the bootstrap remains unconsumed by `Program.cs`, App and Agent; no
route, registration, response serialization, listener change or UI is added.
The internal unregistered Google runtime startup coordinator is complete with
8 generated-key, in-memory-configuration and fake-handler cases. It loads all
three existing non-secret configuration surfaces, performs pure admission and
validates every narrow runtime port before asking the explicit handler factory
for resources. Disabled, malformed or incomplete input creates no handler and
resolves no reference. Null or failed staged factory output releases every
returned handler, while successful pairs transfer exactly once to the existing
plan bootstrap and retain its downstream cleanup. The four focused
configuration/admission/bootstrap/builder suites pass 40/40. The complete
normal Integration suite passes 937 tests with 3 explicit external cases
skipped; the cumulative normal suite is 2063 passing tests. Release Build exits
0 with 0 errors and 27 known `NU1900` audit-endpoint warnings. The coordinator
remains unconsumed by `Program.cs`, App and Agent and adds no route,
registration, response serialization, listener change or UI.
The internal unregistered one-shot Google runtime startup lifetime is complete
with 8 generated-key, in-memory-configuration and fake-handler cases. One gate
serializes concurrent startup and disposal, retains at most one successful final
composition, clears startup inputs after the first outcome and never creates a
second handler pair. Failure or cancellation permanently closes the lifetime;
disposal waits for active startup and releases the owned composition exactly
once. The five focused lifetime/startup/admission/bootstrap/builder suites pass
48/48. The complete normal Integration suite passes 945 tests with 3 explicit
external cases skipped; the cumulative normal suite is 2071 passing tests.
Release Build exits 0 with 0 errors and 27 known `NU1900` audit-endpoint
warnings. The lifetime remains unconsumed by `Program.cs`, App and Agent and
adds no route, registration, response serialization, listener change or UI.
The one-shot lifetime now also provides the internal unregistered runtime
operation facade. Preparation and authenticated decoded-callback completion are
forwarded only while the lifetime is started and remain under the same gate as
startup and disposal. Before startup or after closure they return the existing
generic `null`/`Failed` results. Callback correlation remains borrowed, and
disposal waits for an active fake token exchange before releasing handlers and
the final composition. Four additional generated-key and fake-HTTP cases bring
the lifetime suite to 12/12 and the five focused suites to 52/52. The complete
normal Integration suite passes 949 tests with 3 explicit external cases
skipped; the cumulative normal suite is 2075 passing tests. Release Build exits
0 with 0 errors and 27 known `NU1900` audit-endpoint warnings. No production
consumer, route, registration, response serialization, listener change or UI is
added.
Authorization preparation is now bound to the exact admitted public HTTPS
origin and Google client ID. The successful internal bootstrap result carries
those two redacted non-secret values with its owned composition; the startup
lifetime retains only that immutable binding and clears it on failure or
disposal. Its new narrow preparation request exposes only the desktop loopback
redirect and PKCE challenge, so an operation caller cannot substitute origin or
client ID. One additional mutation case proves post-start configuration changes
do not alter the generated authorization request. The lifetime suite passes
13/13 and the five focused suites pass 53/53. The complete normal Integration
suite passes 950 tests with 3 explicit external cases skipped; the cumulative
normal suite is 2076 passing tests. Release Build exits 0 with 0 errors and 27
known `NU1900` audit-endpoint warnings. No production consumer, route,
registration, response serialization, listener change or UI is added.
The bounded ownership audit from activation loading through runtime operations
is complete. It confirmed existing exact cleanup for protected secrets,
repository/data-source handles, signing and refresh-hash keys, callback
correlation and transferred owned results. Two concrete handler gaps were
closed: aliased token/JWKS handler instances now fail before resolution and are
disposed exactly once, and cancellation immediately after token-handler
creation now prevents JWKS creation while releasing the partial handler. Three
regression cases bring the five focused suites to 56/56. The complete normal
Integration suite passes 953 tests with 3 explicit external cases skipped; the
cumulative normal suite is 2079 passing tests. Release Build exits 0 with 0
errors and 27 known `NU1900` audit-endpoint warnings. The audited chain remains
unconsumed and adds no route, registration, response serialization, listener
change or UI.
The documentation-only Google authenticated runtime activation review is
complete. `docs/GOOGLE_AUTHENTICATED_RUNTIME_ACTIVATION_REVIEW.md` records the
current enforced disabled state, ten independently blocked production decision
areas, their required evidence, the ordered activation sequence and explicit
non-decisions. ADR 0199 keeps activation blocked and clarifies that readiness,
admission and successful internal construction grant no route authority. The
ADR index now includes 0181-0199. `Program.cs`, the three-route manifest,
loopback listener, unavailable readiness source and disabled public capability
document are unchanged. ADR-link validation passes, the five focused suites
remain 56/56, and the complete normal Integration suite remains 953 passing
tests with 3 explicit external cases skipped. Release Build exits 0 with 0
errors and 27 known `NU1900` audit-endpoint warnings.
Phase 2C single-monitor launch/discovery/placement path is accepted. Do not claim
multi-monitor hardware acceptance unless a second display later becomes
available and the parallel procedure passes.
Protocol v9,
`HTTPS` validation, persistence, default-browser execution, UI, and focused
tests are in place for the website action. The responsive-layout, keyboard-navigation,
screen-reader semantics, localization parity, command-state, and
device-selection feedback, Agent reconnect, App-close/Agent-survival, and
single-instance contention, cold-start recovery, global-mode, capture, binding,
device-settings, scan/identify lifecycle, foreground-request/background-poll
ordering, shutdown/cancellation/timeout lifecycle, packaged portable-launch,
and final documentation/Git-cleanliness audits are complete. The real-hardware
Profile/Layer acceptance check is also complete. No Phase 0/1 implementation
or acceptance task remains pending. Do not enable unrelated future services.

## Important project files

- `AGENTS.md` - repository safety and completion rules.
- `README.md` - project overview and entry points.
- `docs/ARCHITECTURE.md` and `docs/adr/` - architecture and durable decisions.
- `docs/adr/0050-automation-plan-proposal-boundary.md` - proposal-only Phase 2A
  trust boundary and staged delivery decision.
- `docs/adr/0051-feature-gated-automation-composer-preview.md` - disabled preview
  gate, cancellation, and fail-closed UI projection.
- `docs/adr/0052-approved-automation-plan-and-write-contract.md` - explicit
  approval and optimistic idempotent repository decision.
- `docs/adr/0053-approved-automation-plan-sqlite-storage.md` - additive bounded
  SQLite plan storage and strict reload validation.
- `docs/adr/0054-approved-plan-compiler-boundary.md` - fail-closed compilation
  into existing allowlisted binding/action types.
- `docs/adr/0055-controlled-local-audio-catalog.md` - controlled opaque local
  audio import and resolver trust boundary.
- `docs/adr/0056-controlled-local-video-catalog.md` - controlled opaque local
  MP4/WebM import trust boundary.
- `docs/adr/0057-inert-local-media-preview-preparation.md` - cancellable
  one-active preview preparation boundary without playback.
- `docs/adr/0058-gated-controlled-video-playback-action.md` - opaque video
  action, execution-time revalidation and disabled completion-aware host.
- `docs/adr/0059-bounded-media-completion-wait.md` - bounded completion wait
  preserving immediate legacy audio playback.
- `docs/adr/0060-inert-local-media-playlist-aggregate.md` - bounded typed local
  playlist aggregate and optimistic transition contract.
- `docs/adr/0061-strict-local-playlist-sqlite-storage.md` - additive strict
  playlist persistence and migration boundary.
- `docs/adr/0062-inert-approved-plan-key-assignment.md` - exact-revision plan
  assignment coordination without execution or production wiring.
- `docs/adr/0063-strict-automation-plan-binding-draft-storage.md` - strict
  transactional assignment drafts isolated from live Phase 1 bindings.
- `docs/adr/0064-inert-binding-draft-read-and-compatibility.md` - strict draft
  projection and explicit runtime compatibility classification.
- `docs/adr/0065-gated-compatible-binding-promotion.md` - exact-revision fresh
  compilation before delegating a compatible live-binding write.
- `docs/adr/0066-durable-phase1-compatible-live-binding-writer.md` - atomic
  compatible live-binding write with bounded durable replay receipts.
- `docs/adr/0067-production-disabled-local-automation-workflow.md` - ordered
  approval-to-assignment facade and explicit default-disabled feature gate.
- `docs/adr/0068-self-versioned-local-workflow-agent-command.md` - bounded
  additive workflow command preserving protocol v9.
- `docs/adr/0069-gated-agent-local-workflow-service.md` - strict mapping and
  Agent-owned composition after the production-disabled gate.
- `docs/adr/0070-disabled-app-workflow-submission-coordinator.md` - exact
  reviewed-proposal submission lifecycle behind two disabled gates.
- `docs/adr/0071-preview-submission-lifecycle-wiring.md` - current-preview
  ownership and stale transient proposal clearing.
- `docs/adr/0072-disabled-explicit-workflow-approval-model.md` - exact-ID
  approval interaction and closed submission states.
- `docs/adr/0073-double-gated-composer-approval-control.md` - localized
  confirmation UI hidden behind both future gates.
- `docs/adr/0074-app-level-hidden-approval-binding-audit.md` - real WPF gate,
  command-binding and localization parity coverage.
- `docs/adr/0075-inert-exact-monitor-target-contracts.md` - strict opaque
  monitor snapshots and exact no-fallback target resolution.
- `docs/adr/0076-unregistered-windows-monitor-discovery.md` - fresh bounded
  Win32 topology enumeration with privacy-preserving identity mapping.
- `docs/adr/0077-inert-exact-launched-window-selection.md` - exact launched
  process ownership and title-free fail-closed window selection.
- `docs/adr/0078-unregistered-bounded-windows-window-discovery.md` - bounded
  cancellable Win32 polling and ephemeral selected-handle registry.
- `docs/adr/0079-inert-exact-window-placement-validation.md` - exact reviewed
  topology and physical-pixel placement validation.
- `docs/adr/0080-production-disabled-one-use-window-placement.md` - gated
  one-use no-focus Win32 placement and closed native failures.
- `docs/adr/0081-inert-reviewed-multi-monitor-browser-plan.md` - bounded exact
  targets, safe HTTPS destinations and fail-closed reviewed topology.
- `docs/adr/0082-title-and-path-free-multi-monitor-preview.md` - complete safe
  preview rows with no native title, device path or partial result.
- `docs/adr/0083-path-free-browser-launch-contract.md` - separate opaque
  resource/destination launch intent and exact process receipt.
- `docs/adr/0084-production-disabled-single-browser-step-coordinator.md` -
  exact fresh-topology launch/discovery/placement composition.
- `docs/adr/0085-unregistered-supported-browser-launcher.md` - false-gated
  allowlisted Windows browser process start with separate arguments.
- `docs/adr/0086-bounded-expiring-window-token-registry.md` - four independent
  expiring one-use native window leases.
- `docs/adr/0087-production-disabled-complete-browser-plan-coordinator.md` -
  exact sequential/parallel whole-plan orchestration.
- `src/KeyDeckStudio.Agent/Automation/AgentLocalAutomationWorkflowCommandService.cs`
  - fail-closed contract mapper and Agent workflow composition boundary.
- `src/KeyDeckStudio.App/Services/LocalAutomationWorkflowSubmissionCoordinator.cs`
  - inert App request construction, cancellation and transient-state boundary.
- `src/KeyDeckStudio.Application/AutomationPlans/LocalAutomationWorkflow.cs` -
  production-disabled safe orchestration facade.
- `src/KeyDeckStudio.Application/AutomationPlans/AutomationPlanAssignmentService.cs`
  - revalidation, compilation and optimistic inert-write coordinator.
- `src/KeyDeckStudio.Infrastructure/Persistence/AutomationPlanBindingDraftWriter.cs`
  - unregistered optimistic SQLite draft writer and strict snapshot validator.
- `src/KeyDeckStudio.Infrastructure/Media/FileSystemLocalMediaCatalog.cs` -
  unregistered controlled local media adapter and audio resolver.
- `src/KeyDeckStudio.Infrastructure/Media/FileSystemLocalVideoCatalog.cs` -
  unregistered controlled local video adapter.
- `src/KeyDeckStudio.Application/Media/LocalMediaPreviewCoordinator.cs` - inert
  one-active preview preparation lifecycle.
- `src/KeyDeckStudio.Core/AutomationPlans/` - inert typed request and proposal
  models.
- `src/KeyDeckStudio.Application/AutomationPlans/` - provider, deterministic
  parser adapter, validator, and permission analyzer.
- `tests/KeyDeckStudio.Application.Tests/AutomationPlanProviderTests.cs` -
  focused proposal safety and validation coverage.
- `docs/COMMUNITY_PLATFORM.md` and the linked authentication/media/camera/
  moderation/sync documents - disabled future-platform contracts.
- `src/KeyDeckStudio.Identity/CreatorProfileDisclosureContracts.cs` - disabled
  owner-controlled disclosure state and repository contracts.
- `src/KeyDeckStudio.Identity/AccountDeletionWorkflowContracts.cs` and
  `AccountDeletionWorkflowTransitions.cs` - disabled resumable deletion state.
- `src/KeyDeckStudio.Identity/AccountDataExportContracts.cs` and
  `AccountDataExportTransitions.cs` - disabled allowlisted export workflow.
- `src/KeyDeckStudio.Identity/IdentityWorkflowCapabilityPolicy.cs` - audited
  fail-closed Phase A account-status and feature-gate matrix.
- `src/KeyDeckStudio.Identity/PrivateMediaUploadAdmission.cs` - disabled private
  declared-media admission using the shared Core future taxonomy.
- `src/KeyDeckStudio.Identity/PrivateMediaUploadReservationContracts.cs` -
  disabled atomic owner quota and reservation boundary.
- `src/KeyDeckStudio.Identity/PrivateMediaUploadQuarantineCompletion.cs` -
  disabled server-owned completion receipt and pure idempotent transition.
- `src/KeyDeckStudio.Identity/PrivateMediaUploadQuarantineInspection.cs` -
  disabled server-owned inspection facts and pure fail-closed eligibility gate.
- `src/KeyDeckStudio.Identity/PrivateMediaUploadMetadata.cs` - disabled bounded
  server-extracted metadata and type-specific eligibility policy.
- `src/KeyDeckStudio.Identity/PrivateMediaProcessingLease.cs` - disabled
  allowlisted resource-bounded processing lease and terminal transitions.
- `src/KeyDeckStudio.Identity/PrivateMediaDerivedOutputManifest.cs` - disabled
  exact server-derived output role manifest and pure recording transition.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaAssetDraft.cs` - disabled
  private pending owner-bound asset draft and pure creation transition.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaEditableMetadata.cs` -
  disabled bounded exact-owner metadata edit and optimistic transition.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaModerationIntake.cs` -
  disabled immutable exact-snapshot moderation-intake receipt.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaModerationDecision.cs` -
  disabled trusted immutable moderation review decision.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaModerationOwnerProjection.cs`
  - disabled exact-owner safe review-result projection.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaModerationAppeal.cs` -
  disabled bounded exact-owner Pending moderation appeal.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaModerationAppealResolution.cs`
  - disabled independent trusted-human immutable appeal resolution.
- `src/KeyDeckStudio.Identity/PrivateProcessedMediaModerationAppealOwnerProjection.cs`
  - disabled exact-owner safe appeal-result projection.
- `src/KeyDeckStudio.Identity/PrivateSoundboardCollectionDraft.cs` - disabled
  private exact-owner ordered Soundboard draft and pure save transition.
- `src/KeyDeckStudio.Identity/PrivateSoundboardOwnerProjection.cs` - disabled
  exact-owner detail projection with current SoundClip revalidation.
- `src/KeyDeckStudio.Identity/PrivateSoundboardArchiveLifecycle.cs` - disabled
  reversible exact-owner archive/restore transition.
- `src/KeyDeckStudio.Identity/PrivateSoundboardOwnerIndexProjection.cs` -
  disabled bounded exact-owner Active/Archived index projection.
- `docs/PHASE1_VERIFICATION_STATUS.md` - current verification evidence.
- `docs/PHASE_C_SOUNDBOARD_STATUS.md` - closed disabled Soundboard contract
  boundary and runtime-isolation evidence.
- `docs/MANUAL_TEST_PHASE1.md` - required real-hardware acceptance procedure.
- `docs/MANUAL_TEST_PHASE2C.md` - explicit preview/execute multi-monitor
  browser-window verification with no production enablement.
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
- `src/KeyDeckStudio.Core/Future/FuturePlatformContracts.cs` - disabled future
  feature catalog and stable planning enums.
- `src/KeyDeckStudio.Identity/` - inert Phase A identity/profile contracts and
  authorization state transitions/trust-boundary validation; not referenced by
  the App or Agent.
- `src/KeyDeckStudio.Community.Api/` - separate Phase 2D health-only executable
  with every Identity capability disabled.
- `src/KeyDeckStudio.Community.Persistence/` - provider-neutral five-table
  Identity relational model plus pinned Npgsql and an offline initial migration;
  no connection or runtime registration.
- `src/KeyDeckStudio.Community.Persistence/Migrations/` - generated PostgreSQL
  initial migration and matching model snapshot; never applied by production.
- `src/KeyDeckStudio.Community.Api/CommunityPostgreSqlDataSourceFactory.cs` -
  unregistered strict payload parser and hardened unopened Npgsql handle.
- `tests/KeyDeckStudio.IntegrationTests/CommunityPostgreSqlDataSourceFactoryTests.cs`
  - payload allowlist, security override, redaction, disposal and no-network
  verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityCreateOrLinkRepository.cs`
  - narrow unregistered serializable create-or-link adapter.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityCreateOrLinkRepositoryTests.cs`
  - relational atomicity, policy, rollback, bound and cancellation verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityRepositoryReader.cs`
  - unregistered exact and bounded `IIdentityRepositoryReader` adapter.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityRepositoryReaderTests.cs`
  - exact lookup, stable bound, invalid-row and cancellation verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityUnlinkRepository.cs`
  - narrow unregistered serializable unlink adapter.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityUnlinkRepositoryTests.cs`
  - ownership, recent-authentication, final-link and cancellation verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityRefreshTokenRepository.cs`
  - narrow unregistered hashed-token rotation adapter.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityRefreshTokenRepositoryTests.cs`
  - atomicity, idempotency, collision and optimistic-revision verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityAuthorizationCodeRepository.cs`
  - unregistered serializable `IAuthorizationCodeConsumer`.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityAuthorizationCodeRepositoryTests.cs`
  - exact hashed consume, PKCE/redirect, expiry and one-time verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityTokenFamilyRepository.cs`
  - bounded unregistered serializable `ITokenFamilyRevoker`.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityTokenFamilyRepositoryTests.cs`
  - atomic family, idempotency, limits, timeline and cancellation verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityLogoutRepository.cs`
  - narrow unregistered serializable single-session logout.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityLogoutRepositoryTests.cs`
  - exact session, family atomicity, idempotency and bounds verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityLogoutAllRepository.cs`
  - bounded unregistered serializable account-wide logout.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityLogoutAllRepositoryTests.cs`
  - security-version, all-family, repeat and bound verification.
- `src/KeyDeckStudio.Community.Persistence/CommunityIdentityWorkflowRepository.cs`
  - unregistered complete Identity repository composition.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityWorkflowRepositoryTests.cs`
  - interface, shared-state and cancellation-isolation verification.
- `src/KeyDeckStudio.Community.Api/CommunityIdentityRepositoryComposition.cs`
  - owned unregistered Npgsql/context/repository lifetime.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityRepositoryCompositionTests.cs`
  - ownership, disposal, use-after-dispose and redaction verification.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityRealPostgreSqlAcceptanceTests.cs`
  - opt-in disposable PostgreSQL migration, rollback and concurrency evidence.
- `src/KeyDeckStudio.Community.Persistence/CommunityPostgreSqlSerializableRetryExecutor.cs`
  - bounded retry for definitively aborted PostgreSQL create-or-link attempts.
- `src/KeyDeckStudio.Community.Api/CommunityIdentitySchemaReadinessProbe.cs`
  - unregistered bounded exact-migration readiness with generic outcomes.
- `src/KeyDeckStudio.Community.Api/CommunityPostgreSqlRuntimeReadinessSource.cs`
  - unregistered short-lived schema and exact-reference evidence adapter.
- `src/KeyDeckStudio.Community.Api/CommunityResolvedRuntimeReadinessSource.cs`
  - one bounded exact-reference proof with immediate secret-buffer disposal.
- `src/KeyDeckStudio.Community.Api/WindowsCredentialManagerProtectedReferenceResolver.cs`
  - current-user namespaced read-only protected-secret adapter.
- `src/KeyDeckStudio.Community.Api/CommunityIdentityRepositoryBootstrap.cs`
  - bounded secret-to-unopened-owned-repository composition.
- `tests/KeyDeckStudio.IntegrationTests/CommunityCredentialManagerRealAcceptanceTests.cs`
  - explicit temporary native-credential, TLS, migration and cleanup evidence.
- `src/KeyDeckStudio.Community.Api/CommunityProtectedPayloadValidators.cs`
  - exact ES256 PKCS#8 and strict Google registration payload validation.
- `src/KeyDeckStudio.Community.Api/CommunityEs256SigningKeyHandle.cs`
  - disposable non-exporting bounded ES256 signing primitive.
- `src/KeyDeckStudio.Identity/AccessTokenContracts.cs`
  - pure exact short-lived envelope and current-state acceptance policy.
- `src/KeyDeckStudio.Community.Api/CommunityAccessTokenCodec.cs`
  - unregistered canonical ES256 compact-token issuer and validator.
- `src/KeyDeckStudio.Community.Api/CommunityAccessTokenIssuanceCoordinator.cs`
  - unregistered active-account/live-session gate over injected time and ID.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationRequest.cs`
  - pure fixed Google authorization request with state, nonce and PKCE S256.
- `src/KeyDeckStudio.Identity/ProviderAuthorizationAttemptContracts.cs`
  - hashed one-use provider state and opaque transient-secret ownership.
- `src/KeyDeckStudio.Community.Api/CommunityInMemoryProviderAuthorizationAttemptStore.cs`
  - bounded atomic reference adapter with transient-verifier zeroization.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCallbackContracts.cs`
  - strict code-or-error callback and token-free verified-identity exchange port.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCallbackCoordinator.cs`
  - unregistered state-consume/exchange orchestration with secret disposal.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleHttpsTokenEndpointTransport.cs`
  - unregistered fixed Google code exchange with protected registration,
    bounded response and zeroed sensitive form bytes.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleHttpsTokenEndpointTransportTests.cs`
  - fake-only exact request, failure, timeout, cancellation and disposal
    verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCodeExchangeComposition.cs`
  - owned unregistered token/JWKS/cache/verifier composition.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleAuthorizationCodeExchangeCompositionTests.cs`
  - generated-key fake-HTTP end-to-end and ownership verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCallbackFlowComposition.cs`
  - owned unregistered attempt-store/callback/verified-exchange flow.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCallbackQueryParser.cs`
  - pure strict decoded-query to normalized-callback parser.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackCorrelation.cs`
  - redacted server-owned callback-correlation contract.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationAttemptPreparation.cs`
  - owned CSPRNG preparation and atomic private-attempt storage.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleAuthorizationAttemptPreparerTests.cs`
  - deterministic derivation, failure, ownership and storage verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackCookiePolicy.cs`
  - exact value-free secure write/deletion metadata policy.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleCallbackCookiePolicyTests.cs`
  - exact metadata, hostile mutation and diagnostic verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackBrowserResponsePolicy.cs`
  - generic bounded no-store response and mandatory deletion policy.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleCallbackBrowserResponsePolicyTests.cs`
  - outcome, redaction, mutation and deletion verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackRequestAdapter.cs`
  - bounded decoded-query and borrowed-cookie orchestration boundary.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleCallbackRequestAdapterTests.cs`
  - exact forwarding, bounds, ownership and cancellation verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackResponseWriter.cs`
  - exact validated host mutation ordering over a fake response sink.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleCallbackResponseWriterTests.cs`
  - ordering, cancellation, failure and single-deletion verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackHostCoordinator.cs`
  - fake-only request-adapter to response-writer orchestration.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleCallbackHostCoordinatorTests.cs`
  - complete fake host order, cancellation and ownership verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationHostComposition.cs`
  - owned unregistered preparation-to-callback host lifetime.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAspNetCallbackAdapters.cs`
  - strict unregistered callback request/response framework adapters.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAspNetAuthorizationHost.cs`
  - owned unregistered authorization start and callback composition.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAspNetAuthorizationStartWriter.cs`
  - exact secure-cookie and Google redirect response writer.
- `src/KeyDeckStudio.Identity/GuestModeCapabilityPolicy.cs`
  - pure local-versus-account-gated product-operation boundary.
- `tests/KeyDeckStudio.Identity.Tests/GuestModeCapabilityPolicyTests.cs`
  - complete Guest Mode and independent remote-gate matrix.
- `src/KeyDeckStudio.Identity/EmailAuthenticationContracts.cs`
  - disabled canonical email, opaque password and recovery security contracts.
- `tests/KeyDeckStudio.Identity.Tests/EmailAuthenticationContractsTests.cs`
  - complete contract, ownership, readiness and public-result coverage.
- `src/KeyDeckStudio.Identity/EmailAuthenticationTransitions.cs`
  - pure exact-revision registration, verification and recovery transitions.
- `tests/KeyDeckStudio.Identity.Tests/EmailAuthenticationTransitionsTests.cs`
  - transition replay, proof ownership, revision and generic-result coverage.
- `src/KeyDeckStudio.Identity/EmailCredentialRepositoryContracts.cs`
  - narrow atomic canonical-address and purpose-bound proof repository port.
- `tests/KeyDeckStudio.Identity.Tests/EmailCredentialRepositoryTests.cs`
  - concurrency, replay, rollback, lookup and cancellation verification.
- `src/KeyDeckStudio.Identity/EmailSignInCoordinator.cs`
  - unregistered generic sign-in ordering and active-account admission.
- `tests/KeyDeckStudio.Identity.Tests/EmailSignInCoordinatorTests.cs`
  - fake-only failure parity, lifecycle, cancellation and disposal coverage.
- `src/KeyDeckStudio.Identity/EmailAccountRegistration.cs`
  - unregistered coordinator and atomic account-plus-credential writer port.
- `tests/KeyDeckStudio.Identity.Tests/EmailAccountRegistrationTests.cs`
  - concurrency, idempotency, rollback, cancellation and disposal coverage.
- `src/KeyDeckStudio.Identity/EmailVerificationProofPreparation.cs`
  - digest-only reservation and fake-delivery preparation with owned tokens.
- `tests/KeyDeckStudio.Identity.Tests/EmailVerificationProofPreparationTests.cs`
  - no-op parity, rollback, cancellation and token-disposal coverage.
- `src/KeyDeckStudio.Identity/EmailVerificationCompletion.cs`
  - exact proof/revision completion with owned presented-token disposal.
- `tests/KeyDeckStudio.Identity.Tests/EmailVerificationCompletionTests.cs`
  - concurrent consumption, replay, failure parity and lifecycle coverage.
- `src/KeyDeckStudio.Identity/EmailPasswordRecoveryProofPreparation.cs`
  - verified-address recovery proof reservation and fake-delivery boundary.
- `src/KeyDeckStudio.Identity/EmailPasswordRecoveryCompletion.cs`
  - exact recovery consumption and opaque password-reference replacement.
- `tests/KeyDeckStudio.Identity.Tests/EmailPasswordRecoveryProofPreparationTests.cs`
  and `EmailPasswordRecoveryCompletionTests.cs`
  - recovery no-op, rollback, concurrency, replacement and lifecycle coverage.
- `src/KeyDeckStudio.Identity/EmailPasswordCredentialLease.cs`
  - staged opaque password-reference commit/rollback ownership contract.
- `src/KeyDeckStudio.Identity/EmailAccountRegistration.cs`
  and `EmailPasswordRecoveryCompletion.cs`
  - lease-integrated registration and owned recovery completion.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleAuthorizationCallbackQueryParserTests.cs`
  - exact, ambiguous, duplicate, unknown and bounded query verification.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityPostgreSqlMigrationTests.cs`
  - offline provider, SQL-shape, no-secret and model-drift verification.
- `tests/KeyDeckStudio.IntegrationTests/CommunityIdentityPersistenceModelTests.cs`
  - exact relational-shape, bound, index, concurrency and credential-column
  assertions.
- `tests/KeyDeckStudio.IntegrationTests/CommunityApiProcessTests.cs` - real
  loopback HTTP proof for generic liveness, blocked readiness and absent account
  routing.
- `src/KeyDeckStudio.Identity/IdentityAbuseProtection.cs` - pure fixed-window
  abuse policy and replay/idempotency contracts with no production adapter.
- `src/KeyDeckStudio.Identity/IdentityRequestPipeline.cs` - internal admission
  ordering and generic public-result mapping with no request execution.
- `src/KeyDeckStudio.Identity/IdentityRequestCompletion.cs` - pure completion
  lease, lifecycle, replay-effect and minimal audit contracts.
- `src/KeyDeckStudio.Identity/CreatorProfileContracts.cs` - additive Creator
  Profile aggregate, validation and atomic repository contracts.
- `src/KeyDeckStudio.Identity/CreatorProfileReadPolicy.cs` - internal read
  authorization and safe public projection policy.
- `src/KeyDeckStudio.Application/CameraEffects/CameraEffectContracts.cs` - inert
  provider seam with no registered implementation.
- `tests/` - unit and integration coverage.
- `tools/scripts/Run-Phase1.ps1` - repo-local manual launch entry point.
- `tools/scripts/Publish-Phase1.ps1` - repository-local portable bundle entry
  point.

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
.\tools\scripts\Invoke-RepoDotNet.ps1 run --project src/KeyDeckStudio.Agent/KeyDeckStudio.Agent.csproj --configuration Release --property:Platform=x64 --no-build --no-launch-profile
```

Run the App against an already running Agent:

```powershell
$env:KEYDECKSTUDIO_DATA_ROOT = (Join-Path (Get-Location) '.artifacts\manual-data')
.\tools\scripts\Invoke-RepoDotNet.ps1 run --project src/KeyDeckStudio.App/KeyDeckStudio.App.csproj --configuration Release --property:Platform=x64 --no-build --no-launch-profile
```

Build and run the portable bundle:

```powershell
.\tools\scripts\Publish-Phase1.ps1
$env:KEYDECKSTUDIO_DATA_ROOT = (Join-Path (Get-Location) '.artifacts\portable-data')
& .\.artifacts\publish\phase1-x64\KeyDeckStudio.App.exe
```
