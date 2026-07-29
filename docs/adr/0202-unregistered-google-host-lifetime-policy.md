# ADR 0202: Unregistered Google host lifetime policy

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADRs 0195, 0196 and 0201
- Depends on: ADR 0199

## Context

The startup lifetime can close admission before draining, but no owner selected
the startup failure behavior, bounded host-stop observation or responsibility
for disposal after an observation timeout. Those decisions can be made at an
internal unregistered boundary without choosing a host registration mechanism.

## Decision

Add one internal `CommunityGoogleAuthenticatedRuntimeHostLifetime` that owns the
existing startup lifetime and is the only intended boundary for startup,
preparation, callback completion and stop.

Startup is fail closed. A closed result or exception immediately starts and
awaits uncancelled owned disposal before returning or rethrowing. Stop is
idempotent: it closes admission and creates exactly one cached disposal task.
It observes that task for at most 15 seconds. Expiry returns a generic
`DrainTimedOut` result but does not cancel, detach or replace the disposal task.
Cancellation affects only the caller's observation; later stop or
`DisposeAsync` continues awaiting the same owned task.

The default and maximum drain observation is 15 seconds. Narrower durations are
accepted only as an internal test seam; zero, negative and longer durations are
rejected. Diagnostics expose only Boolean state and bounded labels.

## Consequences

Five fake-only host-lifetime cases cover successful start/repeated stop,
fail-closed startup, active-operation timeout, observation cancellation, bounds
and redacted diagnostics. Existing lifetime cases continue to prove admission
closure and exact ownership.

The internal startup/shutdown policy is now defined, but no host registration
or deployment integration is authorized. A later decision must prove the
actual host owns final disposal through process teardown even after the
15-second observation expires.

No `IHostedService`, dependency-injection registration, route, listener,
response serialization, production credential, real Google traffic, Driver or
UI is added.
