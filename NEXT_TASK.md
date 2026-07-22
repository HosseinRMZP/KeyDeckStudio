# Next task

## Objective

Return to Phase 1 and perform a focused Agent disconnect/reconnect state audit
while Keyboard Designer is open; add no new product feature.

## First scope

- Verify Agent-dependent Designer commands disable promptly when the Agent
  disconnects, including during a pending device selection.
- Verify reconnect restores the Agent-confirmed selection, feedback, and command
  states without duplicating a request or retaining a stale error.
- Verify the App remains responsive and its existing reconnect loop stays
  bounded throughout the transition.
- Fix only confirmed lifecycle-state defects; do not execute bindings or change
  physical device state during automated verification.

## Acceptance criteria

- Disconnect fails closed and reconnect restores the confirmed Designer state
  without stale pending selection or enabled dead actions.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
