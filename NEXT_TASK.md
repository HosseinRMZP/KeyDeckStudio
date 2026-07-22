# Next task

## Objective

Return to Phase 1 and perform a focused global operating-mode command handshake
audit; add no new product feature.

## First scope

- Verify `Enable`, `Pause`, and `Disable` are mutually fail-closed while one mode
  request is pending and cannot queue contradictory requests through rapid clicks.
- Verify the displayed mode changes only from an Agent-confirmed snapshot and a
  failed/disconnected request preserves the last authoritative state.
- Verify reconnect restores command availability without replaying a stale mode
  request; keep emergency-chord behavior unchanged.
- Fix only confirmed command-handshake defects; do not execute bindings or
  change physical device state during automated verification.

## Acceptance criteria

- Mode commands serialize as one logical operation, fail closed while pending or
  disconnected, and recover from the next authoritative Agent snapshot.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
