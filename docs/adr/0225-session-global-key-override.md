# ADR 0225: Opt-in session global key override

- Status: Accepted for Phase 1
- Date: 2026-08-01
- Supersedes: the future-only status of `GlobalExclusiveByKey` in ADR 0004

## Context

Phase 1 already recognizes an assigned key from one selected physical keyboard
and runs its safe local action, but Raw Input cannot stop that key from also
reaching the foreground application. The useful compact product needs an
honest optional way to replace the normal Windows behavior without claiming
per-device suppression or introducing a privileged HID filter Driver.

## Decision

The Agent may install one low-level keyboard hook on a dedicated message-loop
thread. The feature is off by default, opt-in, and never persisted: an Agent
restart always returns to the normal fail-open behavior.

When enabled, the immutable blocked set contains only scan-code/extended-flag
identities from enabled bindings for the currently selected device and active
layer. A match is suppressed globally, so the same physical key identity is
affected on every connected keyboard. Device identity is not inferred by
timing or correlation.

The hook callback performs only bounded in-memory matching. It always passes
F12 and injected/lower-integrity-injected events, performs no I/O or action
execution, and fails open when registration is unavailable. Because Windows
does not also deliver a suppressed transition through Raw Input, the callback
copies only its bounded key identity/transition into a 64-item channel. A
background Agent service maps that event to the already synchronized binding
and uses the existing bounded action queue. Overflow drops the newest action
event without blocking the hook; the foreground key remains suppressed.
Pausing, disabling, or using the emergency chord turns the override off
immediately; it does not resume implicitly. Protocol v12 uses a new isolated
pipe name and carries
only the requested Boolean session state and the reported availability/state.

## Consequences

- A user can opt into complete replacement of assigned key behavior without
  elevation, a Driver, generated input, or persistent system changes.
- The feature cannot distinguish the selected keyboard while suppressing; the
  UI must always say that the same key is affected on every keyboard.
- F12 remains available so the existing emergency chord can still be observed.
- Automated tests cover matching, fail-open exceptions, synchronization, IPC
  and UI command state. Real hardware verified the direct suppressed
  transition-to-action path and foreground suppression together on 2026-08-01:
  physical Numpad 1 opened Notepad while the focused Quick Setup field remained
  empty.
- Per-device exclusive suppression remains outside Phase 1 and would require a
  separately authorized and reviewed Driver boundary.
