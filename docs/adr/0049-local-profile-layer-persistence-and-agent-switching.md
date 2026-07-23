# ADR 0049: Local profile/layer persistence and Agent switching

- Status: Accepted
- Date: 2026-07-23

## Context

ADR 0048 fixed the bounded Core invariants but deliberately kept persistence,
IPC, runtime selection and UI absent. Exposing working local profiles now
requires the flat Phase 1 binding store to migrate without losing existing
bindings and requires configuration changes to stop work already queued under
the previous selection.

## Decision

Persist up to sixteen machine-local automation profiles and sixteen layers per
profile in SQLite. A migration creates one fixed default profile and layer,
moves every legacy binding into that layer without changing its identifier or
action payload, removes legacy physical-key duplicates deterministically and
enforces one binding per layer, device and physical key.

The Agent remains the only runtime mutation boundary. IPC protocol `v9`
exposes bounded profile/layer snapshots and revision-checked create, rename,
delete, select and switch operations. Selecting a profile or switching/deleting
a layer invalidates the action-queue generation and cancels an active action,
so queued work from the previous configuration cannot begin afterward.

Binding reads and writes resolve the selected profile and active layer inside
the repository. The App exposes real management controls backed by those Agent
operations; it does not write SQLite directly. Profiles remain local and are
unrelated to `CreatorProfile`, accounts, Community or cloud sync.

SQLite cannot add a foreign key to an existing table without rebuilding it.
The migration therefore adds the non-null layer column and unique index while
the repository explicitly deletes bindings before deleting a layer/profile.
The EF model still records the intended relationship for fresh model
validation. A later schema rebuild may add the physical database constraint.

## Consequences

- Existing Phase 1 bindings survive upgrade in the default local layer.
- The same physical key can safely have a different action in another layer.
- Stale UI operations fail closed through the profile revision.
- Switching is local, atomic at the Agent boundary and does not imply exclusive
  foreground-key suppression; Phase 1 remains `NonExclusivePerDevice`.
- No Driver, elevation, account feature or network dependency is introduced.
