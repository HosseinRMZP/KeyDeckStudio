# ADR 0207: Fail-closed readiness audit before runtime construction

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADRs 0205 and 0206
- Depends on: ADR 0199

## Context

The value-free writer returned an unavailable result but had no consumer. The
readiness gate is the last safe point before outbound handlers, protected
runtime state and repository ownership are constructed, so accepted readiness
must not pass that boundary without its minimal audit event.

## Decision

Require `CommunityGoogleReadinessGatedHostLifetime` to own a minimal audit
writer. After exact four-reference readiness admission succeeds, and before it
calls the host startup boundary, it writes one version-one
`ReadinessAdmission`/`Accepted` event using the same UTC clock boundary.

Only delivered audit permits startup. Invalid, failed or timed-out delivery
closes and disposes the host and returns the existing generic closed startup
result without creating either HTTP handler. Caller cancellation retains the
writer and host cancellation/cleanup contracts.

Blocked readiness never reaches resource construction and therefore does not
depend on successful audit delivery to remain closed. Other startup,
preparation, callback and shutdown audit points remain separate decisions.

## Consequences

Two additional fake-only cases prove the exact value-free readiness event is
delivered before factory use and an unavailable sink prevents all handler
creation. Existing concurrency and shutdown-race coverage remains valid.

The accepted-readiness pre-transition point is fail closed, but no sink backend,
retention/access policy or remaining runtime audit integration is selected.

No production sink, file/database/network write, runtime registration,
`IHostedService`, route, listener, response serialization, Driver or UI is
added.
