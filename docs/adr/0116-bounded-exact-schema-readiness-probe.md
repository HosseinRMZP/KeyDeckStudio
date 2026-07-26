# ADR 0116: Bounded exact schema-readiness probe

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

Real PostgreSQL and TLS acceptance prove the reviewed migration, but production
readiness still uses an immutable unavailable source. A future readiness source
needs a narrow database check that cannot mutate schema, leak connection
details, wait indefinitely or treat an unknown migration as current.

## Decision

Add an unregistered probe over the existing EF context-factory boundary. It
reads the provider's exact known and applied migration identifiers and returns
only `Unavailable`, `Stale` or `Current`.

The probe has a caller-selected positive timeout capped at five seconds.
Internal timeout and known provider failures return generic `Unavailable`;
caller cancellation propagates. Missing, reordered or additional migrations
are `Stale`. No migration is applied and no exception, host, schema name or
credential crosses the result boundary.

## Consequences

Future composition can translate the two safe booleans into existing runtime
readiness evidence without claiming that signing/provider references resolved.
Production keeps the null readiness source and does not register this probe.
