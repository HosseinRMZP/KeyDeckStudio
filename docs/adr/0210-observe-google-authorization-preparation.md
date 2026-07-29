# ADR 0210: Observe Google authorization preparation outcomes

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADR 0206
- Depends on: ADR 0187

## Context

Authorization preparation creates and stores an owned attempt before returning
browser material. Audit therefore occurs after a security transition and
cannot safely roll that transition back when delivery is unavailable.

## Decision

The readiness-gated host observes preparation with value-free
`AuthorizationPreparation` events. An owned result maps to `Accepted`, a null
result to `Rejected`, `OperationCanceledException` to `Cancelled`, and another
escaping exception to `Failed`.

Observation uses the existing bounded writer with an uncancelled token.
Unavailable delivery does not discard an owned result, change a null result,
replace cancellation or replace the original exception.

## Consequences

Fake-only cases cover accepted and rejected results, caller cancellation and
unavailable delivery while preserving result ownership. No request, URI,
correlation, exception text or identifier enters the event.

Callback completion and shutdown audit points remain separate decisions. No
production sink, registration, route, listener, response serialization,
Driver or UI is added.
