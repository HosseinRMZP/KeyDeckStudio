# Roadmap

The roadmap is gated by evidence, not dates. This repository currently addresses **Phase 0 and Phase 1 only**. A project seam, disabled navigation item, or document for a later phase is not an implementation.

## Current phases

### Phase 0 — environment and foundation

- inspect .NET SDK and Git state;
- establish solution/project boundaries, pinned dependencies, analyzers, and repository-local build artifacts;
- write product, architecture, security, privacy, test, format, manual-test, and ADR documentation;
- record the explicit constraint that no Driver is created or installed.

Exit gate: the repository has an understandable build/test path and durable decisions without touching files outside the project.

### Phase 1 — two-keyboard vertical slice

- WPF App and per-user Agent start unelevated;
- Raw Input enumerates keyboard devices and observes device changes;
- user selects a device and captures Numpad 1 from that selected source;
- a versioned binding launches Notepad only from that device;
- repeat suppression, Enabled/Disabled, emergency toggle, diagnostics, and persistence work;
- automated tests and the two-keyboard manual test provide honest evidence.

Exit gate: every criterion in `PRODUCT_SPEC.md` and `MANUAL_TEST_PHASE1.md` passes. Until the physical test is performed, report Phase 1 as built/automated-tested but hardware acceptance pending.

## Deferred phases

## Locally validated extensions beyond the original vertical slice

The user approved the staged Phase 2C multi-monitor track after the complete
Phase 2A/2B milestone. The production-disabled boundary is now complete:
bounded monitor snapshots and exact targets, title-free exact window discovery,
one-use placement, reviewed per-monitor HTTPS plans, safe preview, allowlisted
browser launch, and bounded sequential/parallel orchestration all have focused
coverage. All adapters remain unregistered behind
`MultiMonitorAutomationEnabled=false`; no real browser/window execution or
Phase 2C UI is enabled.

The current development build also contains four individually typed, device-scoped actions:
opening an explicitly selected local application, playing a selected WAV/MP3/WMA file,
inserting bounded explicit single-line text, and the original Notepad action. A local
deterministic Persian/English planner can turn supported prompts into inert proposals for
those handlers. File-backed proposals still require the user-facing picker, edited prompts
invalidate prior proposals, and only the Agent may persist or execute the reviewed binding.

Bindings may also contain a flat reviewed sequence of two to eight steps. Sequences run in
order, stop on the first failure, reject nesting, and allow at most one text action in the
first position. A bounded delay step is available inside sequences. Actions execute on a
separate capacity-64 queue; Paused or Disabled cancels active work and invalidates pending
work so delays cannot starve input evaluation or the emergency control.

This is not a general AI model or a completed Phase 2/4 engine. It has no generated code,
shell commands, network provider, nested/parallel nodes, toggle state, arbitrary
automation, or Community content. The nonexclusive foreground-key limitation also remains.

### Phase 2 — action engine and media

Audio, image overlay, delay, sequence, bounded parallel, toggle state, notifications, action test/dry-run, and execution summaries. Add cycle/depth limits and robust media cleanup before exposing the UI.

### Phase 3 — OBS and profiles

Authenticated obs-websocket with bounded reconnect, scene/source/filter/media/audio actions, sensitive recording/streaming confirmation, foreground-process profiles, priority, and inheritance.

### Phase 4 — action-plan builder

Extend the current bounded local parser into a versioned action-plan builder. Optional
user-key AI providers remain later work. Providers return validated proposals only;
schema/domain/permission validation and explicit preview precede saving, and proposal
creation never executes an action.

### Phase 5 — pack system

Export/import of inert `.keydeckpack` archives with path, size, count, ratio, type, schema, hash, compatibility, and permission checks. No executable community content or plugins.

### Phase 6 — Community service

Separate ASP.NET Core/PostgreSQL service for accounts, publishing, discovery, ratings, comments, reports, and moderation. It remains feature-flagged off until abuse, privacy, deletion, and moderation controls are operational.

The Community roadmap is refined into independently gated increments:

- **Community Phase A:** Authentication, Guest Mode boundary and Creator Profile.
- **Community Phase B:** Media metadata, signed upload sessions, quarantine
  pipeline and private uploads.
- **Community Phase C:** Sounds library, favorites and collections.
- **Community Phase D:** Video memes and bounded overlay integration.
- **Community Phase E:** OBS camera presets and built-in provider effects.
- **Community Phase F:** Public publishing, search, discovery and ranking.
- **Community Phase G:** Likes, follows, comments and notifications.
- **Community Phase H:** isolated Snap Camera Kit Web prototype after approval.

Each phase requires the preceding security/privacy/moderation gates. Project or
contract scaffolding is not phase completion. All future flags default off:
`AccountsEnabled`, `CommunityEnabled`, `UploadsEnabled`,
`SocialFeaturesEnabled`, `CameraEffectsEnabled`, `SnapCameraKitEnabled`,
`CopyrightReportingEnabled`, and `CloudSyncEnabled`.

### Phase 7 — packaging and updates

Self-contained x64 publication, installer/uninstaller, per-user startup, signed releases, bounded update channel, and crash recovery. Installation behavior receives dedicated security and rollback review.

### Phase 8 — optional exclusive-driver research

Documentation and an isolated prototype only after explicit authorization. Research includes KMDF HID filter design, signing, Administrator install/uninstall, recovery, safe-mode compatibility, and fail-open behavior. It must not be built or installed on the user's normal system as part of Phase 0/1.

## Cross-phase gates

Every phase requires versioned contracts, threat-model updates, focused automated tests, real integration evidence where applicable, accessible/locatable UI state, redacted diagnostics, and a manual recovery story. A capability that is unavailable must be absent or clearly disabled with an explanation—never represented by a nonfunctional control.
