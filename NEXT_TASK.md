# Next task

## Objective

Return to Phase 1 and perform a focused simultaneous-launch single-instance
audit for App and Agent; add no new product feature.

## First scope

- Verify a second App launched for the same user/session exits promptly without
  altering or closing the visible first App.
- Verify a second Agent launch exits promptly without replacing the original
  input/persistence owner or changing its process identifier and snapshot.
- Verify near-simultaneous startup remains bounded and does not leave an orphan
  or duplicate owner after the rejected process exits.
- Fix only confirmed single-instance lifecycle defects; do not execute bindings
  or change physical device state during automated verification.

## Acceptance criteria

- Duplicate App and Agent launches fail closed while the original processes stay
  responsive and authoritative.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
