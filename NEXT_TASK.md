# Next task

## Objective

Return to Phase 1 and perform a focused device-selection handshake feedback
audit in Keyboard Designer; add no new product feature.

## First scope

- Verify the UI distinguishes a locally clicked device from a selection that the
  Agent has confirmed.
- Verify pending, successful, and failed selection states provide clear,
  localized, screen-reader-visible feedback.
- Verify a failed selection cannot leave an apparently selected but unusable
  device or enable Agent-dependent actions.
- Fix only confirmed handshake-feedback defects; do not execute bindings or
  change system device state during automated verification.

## Acceptance criteria

- Pending and failed selection states are explicit, fail closed, and recover
  deterministically after a confirmed Agent response.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
