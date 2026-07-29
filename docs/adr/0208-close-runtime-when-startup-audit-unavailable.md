# ADR 0208: Close runtime when accepted-startup audit is unavailable

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADRs 0206 and 0207
- Depends on: ADR 0205

## Context

The readiness audit protects the pre-construction boundary, but successful
runtime construction remained unrecorded. Reporting startup success when its
minimal accepted event cannot be delivered would leave an unaudited owned
runtime available for preparation and callback operations.

## Decision

After the owned host reports successful startup,
`CommunityGoogleReadinessGatedHostLifetime` writes one version-one
`RuntimeStartup`/`Accepted` event through its existing bounded writer. The
event uses a fresh UTC observation after startup completes.

Only delivered startup audit permits the gate to enter its started state and
return the successful startup result. Invalid, failed or timed-out delivery,
or an admitted shutdown observed at this point, closes the gate, immediately
disposes the constructed host and returns the existing generic closed result.
This is compensation by exact owned cleanup, not rollback of construction.

A host startup result that is already closed does not emit an accepted-startup
event. Caller cancellation retains the existing exception and cleanup
contract.

## Consequences

The internal lifetime now has paired value-free success evidence around
construction: accepted readiness before any handler factory use and accepted
startup after ownership is complete. A fake-only failure on the second audit
write proves both handlers are disposed exactly once, repeated startup remains
closed and no successful runtime is returned.

Startup failure outcomes and preparation, callback and shutdown audit points
remain separate decisions. No production sink, retention/access policy,
file/database/network write, runtime registration, `IHostedService`, route,
listener, response serialization, Driver or UI is added.
