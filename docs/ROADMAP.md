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

### Phase 2 — action engine and media

Audio, image overlay, delay, sequence, bounded parallel, toggle state, notifications, action test/dry-run, and execution summaries. Add cycle/depth limits and robust media cleanup before exposing the UI.

### Phase 3 — OBS and profiles

Authenticated obs-websocket with bounded reconnect, scene/source/filter/media/audio actions, sensitive recording/streaming confirmation, foreground-process profiles, priority, and inheritance.

### Phase 4 — action-plan builder

Offline deterministic Persian/English parser first; optional user-key AI provider later. Providers return validated proposals only. Schema/domain/permission validation and explicit preview precede saving; proposal creation never executes an action.

### Phase 5 — pack system

Export/import of inert `.keydeckpack` archives with path, size, count, ratio, type, schema, hash, compatibility, and permission checks. No executable community content or plugins.

### Phase 6 — Community service

Separate ASP.NET Core/PostgreSQL service for accounts, publishing, discovery, ratings, comments, reports, and moderation. It remains feature-flagged off until abuse, privacy, deletion, and moderation controls are operational.

### Phase 7 — packaging and updates

Self-contained x64 publication, installer/uninstaller, per-user startup, signed releases, bounded update channel, and crash recovery. Installation behavior receives dedicated security and rollback review.

### Phase 8 — optional exclusive-driver research

Documentation and an isolated prototype only after explicit authorization. Research includes KMDF HID filter design, signing, Administrator install/uninstall, recovery, safe-mode compatibility, and fail-open behavior. It must not be built or installed on the user's normal system as part of Phase 0/1.

## Cross-phase gates

Every phase requires versioned contracts, threat-model updates, focused automated tests, real integration evidence where applicable, accessible/locatable UI state, redacted diagnostics, and a manual recovery story. A capability that is unavailable must be absent or clearly disabled with an explanation—never represented by a nonfunctional control.
