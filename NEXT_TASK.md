# Next task

## Objective

Return to Phase 1 and perform a focused cold-start/unavailable-Agent retry audit;
add no new product feature.

## First scope

- Verify the App window remains responsive while the initial Agent connection
  is unavailable and startup retries are in progress.
- Verify retry timing has a clear upper bound and the UI exposes unavailable and
  recovered states without retaining a stale error.
- Verify a delayed Agent start is discovered without restarting the App or
  launching duplicate Agents.
- Fix only confirmed startup/retry defects; do not execute bindings or change
  physical device state during automated verification.

## Acceptance criteria

- Cold start and delayed Agent availability remain responsive, bounded, and
  recover to one authoritative Agent without stale UI state.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
