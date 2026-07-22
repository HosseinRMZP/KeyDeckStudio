# ADR 0048: Bounded local Automation Profile and Layer model

- Status: Accepted for staged local implementation
- Date: 2026-07-23

## Context

The accepted Phase 1 store has one flat set of device-scoped bindings. The
product direction needs named local configurations and layers, but adding UI,
IPC or persistence before the ownership and switching rules are stable would
create dead controls or ambiguous execution. `AutomationProfile` must also
remain completely separate from the account-facing `CreatorProfile` in ADR
0012.

## Decision

Introduce an inert Core domain model only. One `AutomationProfile` contains
one to sixteen uniquely named `AutomationLayer` snapshots, an enabled default
layer, one enabled active layer and a positive optimistic-concurrency revision.
One layer contains at most 256 immutable `KeyBinding` objects.

Within a layer, device ID plus scan code plus extended flag identifies one
physical key and may occur only once. The same physical key may have different
bindings in different layers. A binding ID belongs to exactly one layer in a
profile. Names are bounded, trimmed, control-character-free and unique without
regard to case.

Layer switching is a fail-closed compare-and-swap operation. It succeeds only
when the expected profile revision matches and the target layer exists and is
enabled. A successful switch advances the revision once; stale, unknown,
disabled, unchanged or exhausted requests do not mutate the snapshot.

This slice adds no SQLite schema, migration, IPC message, Agent runtime path,
action-queue behavior or UI. A later implementation ADR must migrate legacy
bindings into one default local profile/layer, make the Agent the atomic writer,
and invalidate queued work from the previous layer before exposing a working
switch control.

## Consequences

- Profile/Layer terminology and invariants can be tested without changing the
  accepted Phase 1 runtime.
- The model supports different actions for the same physical key across layers
  while preserving ADR 0011 inside each layer.
- Persistence and runtime switching remain visibly absent until they can be
  delivered end to end; no dead button is added.
- `CreatorProfile`, accounts, Community and cloud sync remain unrelated and
  disabled.
