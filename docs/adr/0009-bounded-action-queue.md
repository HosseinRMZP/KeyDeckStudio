# ADR 0009: Bounded cancellable action execution queue

- Status: Accepted
- Date: 2026-07-18

## Context

Input processing previously awaited application, audio, text, and sequence execution. A
long action could therefore delay later Raw Input processing and the software emergency
control. Adding a delay step on that path would make the problem deterministic.

## Decision

The Agent evaluates bindings on the bounded input queue and submits accepted actions to a
separate bounded queue with capacity 64. One background worker executes actions sequentially,
records the terminal result, and never runs action work in a Raw Input callback.

When the global mode changes to Paused or Disabled, the Agent cancels the active action and
invalidates actions already waiting in the queue. Re-enabling does not revive invalidated
work. Queue length and rejected-action count are exposed through the versioned diagnostics
contract.

A sequence may include cancellable delay steps from 50 through 10,000 milliseconds, with no
more than 30,000 milliseconds of combined delay. Delay remains a sequence-only action.

## Consequences

- Slow actions and delays no longer starve input evaluation or the emergency chord.
- Action ordering is deterministic, but one slow action can delay later actions.
- A full action queue rejects new work and records a bounded diagnostic failure.
- Pause/Disable is fail-safe for pending work, although already-started external processes
  cannot be recalled after Windows has created them.
