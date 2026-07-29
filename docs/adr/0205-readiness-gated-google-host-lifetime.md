# ADR 0205: Readiness-gated Google host lifetime

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Builds on: ADRs 0202-0204
- Depends on: ADR 0199

## Context

The four-reference source and pure admission can produce and validate evidence,
but the internal host lifetime could still be started independently. The final
unregistered ownership boundary must ensure no outbound handler or runtime
resource is constructed before exact readiness succeeds.

## Decision

Add one internal `CommunityGoogleReadinessGatedHostLifetime` that owns the
readiness source and the existing host lifetime for one admitted activation
plan.

The first startup attempt reads evidence, evaluates it against the exact plan
and current UTC time, and delegates to the host only when readiness is accepted.
Concurrent or repeated starts share one serialized attempt. Blocked evidence or
a source exception closes and disposes the owned host before returning or
rethrowing.

Stop marks the readiness gate closed before delegating to the existing bounded
host-stop policy. If stop races an active evidence read, a later successful
read cannot start the already-closed host. Preparation and callback operations
remain within the owned host lifetime and therefore retain its closed generic
results.

Diagnostics expose only Boolean shutdown state and redacted readiness/runtime
labels.

## Consequences

Five fake-only cases prove one evidence read across concurrent starts, blocked
evidence before handler creation, stop racing a delayed read, source-exception
cleanup, plan validation and redacted diagnostics.

The internal chain now enforces readiness before resource construction, but it
remains unregistered. Production still lacks the selected migration runner,
DDL role and concrete read-only PostgreSQL schema-probe adapter plus
target-topology acceptance.

No real connection, migration execution, production resolver, handler traffic,
runtime registration, `IHostedService`, route, listener, response
serialization, Driver or UI is added.
