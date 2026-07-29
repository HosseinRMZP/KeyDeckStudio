# ADR 0204: Bounded four-reference readiness source

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Builds on: ADRs 0116-0118 and 0203
- Depends on: ADR 0199

## Context

Pure four-reference admission cannot create its own evidence. The internal
foundation needs one source that proves the exact protected values were
available and delegates connection validation plus exact schema inspection
without retaining or exposing any secret.

## Decision

Add an internal unregistered readiness source for one already-admitted
activation plan. It resolves provider-registration, PostgreSQL connection,
ES256 signing and refresh-HMAC references concurrently under one total timeout
of at most five seconds.

Provider registration, signing and refresh-HMAC values must pass their existing
exact payload policies. The owned connection value is passed only to a narrow
`ICommunityGoogleConnectionSchemaReadinessProbe` together with the exact
persistence intent. That port is responsible for validating the connection
payload and performing one read-only exact-schema check.

Every temporary secret is disposed on success, rejection, exception,
cancellation and timeout; late bounded resolver results retain their existing
cleanup. Internal failure returns immutable unavailable evidence, while caller
cancellation propagates. Successful output contains only current-version UTC
repository/migration state, the four opaque references and a positive lifetime
no longer than five minutes.

No concrete schema-probe implementation is selected or registered. Diagnostics
redact references, bounds, resolver and probe.

## Consequences

Thirteen fake-only cases cover exact ordered resolution and cleanup, every
missing reference, every locally typed invalid payload, stale schema state,
internal timeout, caller cancellation, probe failure, constructor bounds and
redacted diagnostics.

The internal source and admission boundary are complete, but deployment still
requires a selected migration runner, DDL role and concrete read-only
connection/schema probe with real PostgreSQL acceptance.

No migration is executed, no real connection is opened, and no production
resolver, runtime registration, route, listener, response serialization,
credential, Driver or UI is added.
