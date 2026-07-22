# Next task

## Objective

Return to Phase 1 and perform a focused device rename/layout command handshake
audit; add no new product feature.

## First scope

- Verify rapid repeated rename/layout clicks create only one device-settings
  mutation and contradictory operations cannot cross while pending.
- Update nickname and layout only from an Agent-confirmed snapshot; failure
  must preserve the last authoritative device settings.
- Verify disconnect/reconnect does not replay either mutation and restores the
  persisted nickname/layout without a duplicate request.
- Fix only confirmed device-settings handshake defects; do not change physical
  device state during automated verification.

## Acceptance criteria

- Rename/layout commands serialize as one logical operation, fail closed while
  pending or disconnected, and recover from the next authoritative snapshot.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
