# ADR 0186: Bounded Google authorization preparation request adapter

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The final owned preparation-and-callback composition accepted the preparation
contract directly. A future framework boundary could otherwise invoke entropy
and mutate the attempt store before applying all existing outer input policies.

## Decision

Add one internal framework-neutral adapter over the narrow async preparation
port. Before delegation it requires all four inputs and reuses the existing
non-loopback HTTPS public-origin policy, strict Google client-ID validator,
bounded explicit-port HTTP loopback redirect policy and exact current-version
S256 PKCE policy.

Invalid input and non-cancellation dependency exceptions return one generic
missing result. Caller cancellation propagates. A successful owned preparation
result, including its browser correlation reference, transfers unchanged to
the caller; the adapter never copies or disposes it.

## Consequences

Five fake-only cases cover exact forwarding and ownership, all presence and
existing policy bounds, generic dependency failure, cancellation and redacted
request diagnostics. Invalid input never reaches entropy or the attempt store.

No ASP.NET host wiring, route, runtime registration, response serialization,
network request or UI is added.
