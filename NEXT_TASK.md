# Next task

## Objective

Return to Phase 1 and perform a focused capture start/cancel command handshake
audit; add no new product feature.

## First scope

- Verify capture cannot start before Agent-confirmed device selection and rapid
  repeated start clicks create only one request.
- Verify start and cancel transition only from Agent-confirmed snapshots, remain
  mutually fail-closed while pending, and cannot cross or queue stale requests.
- Verify disconnect during capture clears actionable UI state and reconnect uses
  the Agent-authoritative capture state without replaying start/cancel.
- Fix only confirmed capture-handshake defects; do not execute bindings or
  change physical device state during automated verification.

## Acceptance criteria

- Capture commands serialize as one logical operation, fail closed while pending
  or disconnected, and recover from the next authoritative Agent snapshot.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
