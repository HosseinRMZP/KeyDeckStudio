# ADR 0179: Owned Google callback-to-sign-in composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The owned Google callback flow ended at a verified provider-neutral identity,
while the external sign-in coordinator began there. They had separate
lifetimes, so callback completion could race disposal or outlive the repository
and token composition.

## Decision

Add one internal, unregistered composition that owns a callback flow and an
owned external sign-in completion dependency. One operation gate covers the
entire callback, atomic create-or-link and token-completion sequence plus
disposal.

Only a well-formed `Verified` callback result reaches external sign-in.
Cancelled, failed, malformed, replayed or exceptional callback results return
the same token-free internal failure. Caller cancellation propagates. Disposal
is idempotent and releases both owned lifetimes; sign-in cleanup still runs if
callback disposal throws.

## Consequences

Ten fake-only cases cover verified forwarding, cancelled/failed/malformed
results, replay, callback failure, cancellation, exact dual ownership,
exceptional cleanup and redacted diagnostics.

The existing owned callback and authenticated sign-in compositions implement
only new internal ownership ports. No decoded-query host, ASP.NET wiring, route,
runtime registration, response serialization or UI is added.
