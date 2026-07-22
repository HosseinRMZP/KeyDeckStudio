# Next task

## Objective

Return to Phase 1 and perform a focused device scan/identify lifecycle audit;
add no new product feature.

## First scope

- Verify rapid repeated refresh clicks create one scan request and device
  selection/identification cannot consume stale scan state while pending.
- Verify identification has one bounded listening session, ignores superseded
  observations, and returns to a clear idle state after timeout or cancel.
- Verify disconnect clears active identification and reconnect does not restart
  either scan or identification without an explicit user action.
- Fix only confirmed scan/identify lifecycle defects; do not unplug devices or
  change physical device state during automated verification.

## Acceptance criteria

- Scan/identify operations fail closed while pending or disconnected, reject
  stale observations, and recover from the next authoritative snapshot.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
