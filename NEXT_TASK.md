# Next task

## Objective

Return to Phase 1 and perform a focused App-close/Agent-survival lifecycle audit;
add no new product feature.

## First scope

- Verify closing the App while Keyboard Designer is open exits promptly without
  stopping the independently running Agent.
- Verify the surviving Agent continues to answer snapshots with its last
  committed selection and that reopening the App reconnects to the same Agent
  instead of launching a duplicate.
- Verify shutdown during polling or an in-flight request remains bounded and
  does not surface an unobserved task failure.
- Fix only confirmed lifecycle defects; do not execute bindings or change
  physical device state during automated verification.

## Acceptance criteria

- App close is bounded, Agent ownership survives, and a reopened App reconnects
  to the original Agent process without stale UI state or a duplicate Agent.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
