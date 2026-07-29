# ADR 0201: Close Google runtime admission before shutdown drain

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADRs 0195 and 0196
- Depends on: ADR 0199

## Context

The one-shot runtime lifetime serialized operations and disposal, but a future
host stop could wait behind an active operation while another caller attempted
new work. Host integration remains unselected, so the internal lifetime needs a
host-neutral way to close admission before beginning its uncancelled ownership
cleanup.

## Decision

Add an idempotent `RequestShutdown` transition to the internal startup
lifetime. Startup, preparation and callback completion check that transition
both before waiting for the operation gate and again after acquiring it.
Rejected startup returns the existing closed result, rejected preparation
returns no result, and rejected completion returns the existing generic owned
failure.

`DisposeAsync` requests shutdown before waiting without cancellation for the
active operation. It then closes the lifetime and disposes the owned final
composition exactly once. An operation admitted before the shutdown request is
allowed to finish; no later operation is admitted during that drain.

The shutdown-request state appears only as a Boolean in redacted diagnostics.

## Consequences

Fake-only tests prove shutdown before startup creates no resources and shutdown
during an active callback rejects new preparation/callback work while disposal
continues waiting. No background task is abandoned and handler ownership
remains exact.

This does not choose `IHostedService`, dependency-injection registration,
startup failure behavior or the maximum host drain time. A later host-lifecycle
decision must retain ownership of the uncancelled disposal task even if a
bounded observation period expires.

No route, runtime registration, response serialization, listener change,
production credential, real Google traffic, Driver or UI is added.
