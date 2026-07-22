# Next task

## Objective

Return to Phase 1 and perform a focused binding save/delete command handshake
audit; add no new product feature.

## First scope

- Verify rapid repeated save/delete clicks create only one binding mutation.
- Keep all conflicting binding mutation controls fail-closed while a mutation
  is pending, and update the list only from an Agent-confirmed snapshot.
- Verify request failure or disconnect preserves the authoritative list, and
  reconnect does not replay a pending save/delete operation.
- Fix only confirmed binding-mutation defects; do not execute bindings or
  change physical device state during automated verification.

## Acceptance criteria

- Save/delete commands serialize as one logical operation, fail closed while
  pending or disconnected, and recover from the next authoritative snapshot.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
