# Next task

## Objective

Perform the final focused Phase 1 shutdown, cancellation, timeout, and
late-response lifecycle audit; add no new product feature.

## First scope

- Verify App disposal cancels a pending snapshot poll or foreground Agent
  request without applying a late response or reporting a false disconnect.
- Verify the 750-ms poll timeout and four-second foreground timeout release all
  transient ownership and do not stop later polling or replay a command.
- Verify Agent-client disposal cannot race an in-flight request into an
  unobserved exception or an unbalanced request gate.
- Fix only confirmed lifecycle defects; do not execute bindings or change
  physical device state during automated verification.

## Acceptance criteria

- Shutdown is quiet, late responses are ignored, ownership is always released,
  and a transient timeout permits a later authoritative reconnect poll.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
