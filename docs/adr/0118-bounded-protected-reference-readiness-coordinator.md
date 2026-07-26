# ADR 0118: Bounded protected-reference readiness coordinator

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

Runtime evidence may claim an opaque reference resolved only after its
temporary protected value was actually returned. The proof must not retain,
log or pass that value into schema readiness, and two sequential independent
timeouts could exceed the startup read bound.

## Decision

Add an unregistered coordinator with one total timeout capped at five seconds.
It starts both bounded exact-reference resolutions concurrently, maps a missing
value to a missing resolved-reference claim, and disposes every returned secret
buffer before the operation exits. Only exact opaque references are passed to
the short-lived schema evidence adapter.

Internal timeout returns immutable unavailable evidence; caller cancellation
propagates. The coordinator performs no secret interpretation, database
migration, logging, polling or background work.

## Consequences

Tests can prove exact binding, memory disposal and total timeout behavior
without a real secret store. Production keeps the unavailable readiness source
and null resolver, so this coordinator is never invoked and no capability is
enabled.
