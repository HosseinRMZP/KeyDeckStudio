# ADR 0211: Observe Google callback completion outcomes

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADR 0206
- Depends on: ADR 0185

## Decision

The readiness-gated host observes callback completion with value-free
`CallbackCompletion` events. `Completed` maps to `Accepted`, the generic
`Failed` result maps to `Rejected`, cancellation maps to `Cancelled`, and
another escaping exception maps to `Failed`.

Observation occurs after completion through the bounded writer with an
uncancelled token. Unavailable delivery never discards or inspects an owned
token result and cannot replace cancellation or an original exception.

## Consequences

Fake-only cases cover rejected completion and caller cancellation without
including correlation, query, identity, token or exception values. Shutdown
audit remains a separate decision. No production sink, registration, route,
listener, response serialization, Driver or UI is added.
