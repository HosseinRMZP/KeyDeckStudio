# ADR 0212: Observe the first Google runtime shutdown outcome

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADR 0206
- Depends on: ADRs 0202 and 0205

## Context

The readiness-gated host owns one retained runtime-disposal task. Stop may
complete, time out while disposal continues, be cancelled by its observer or
fail, and repeated stop or disposal calls must not create duplicate lifecycle
events.

## Decision

Observe exactly the first externally completed shutdown outcome with one
value-free `RuntimeShutdown` event:

- a stopped result maps to `Accepted`;
- a bounded drain timeout maps to `TimedOut`;
- `OperationCanceledException` maps to `Cancelled`; and
- another escaping exception maps to `Failed`.

Direct disposal maps successful completion to `Accepted` and another exception
to `Failed` when no earlier stop outcome claimed the event. Observation uses
the bounded writer with an uncancelled token. Unavailable delivery cannot
change the stop result, replace cancellation or failure, cancel retained
disposal, or cause another audit attempt.

## Consequences

Fake-only cases prove successful repeated stop plus disposal emits one event,
timeout retains disposal while emitting one `TimedOut` event, and cancelled
observation emits `Cancelled` without using the caller token for audit.

All internal lifecycle audit points are now selected. A deployment sink,
retention and access policy remain blocked. No production sink, registration,
route, listener, response serialization, Driver or UI is added.
