# ADR 0182: Owned authenticated Google callback request composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The bounded authenticated callback request adapter borrowed its sign-in flow.
Its caller therefore had to coordinate request completion with disposal of the
owned Google callback-to-sign-in composition.

## Decision

Add one internal framework-neutral composition that owns both the bounded
request adapter and an async-disposable decoded authenticated sign-in flow. One
operation gate serializes the entire request completion against disposal.
Disposal clears both retained references before releasing the owned flow, is
idempotent and leaves the composition closed even when owned disposal fails.

The existing Google callback-to-sign-in composition implements the narrow owned
flow contract. Completed authentication results transfer unchanged to the
caller. Correlation references remain borrowed. Invalid requests and dependency
failures preserve the adapter's generic token-free behavior, and caller
cancellation propagates.

## Consequences

Seven fake-only cases cover exact result and borrowed-reference transfer,
bounded rejection, cancellation, idempotent and exceptional disposal, active
operation serialization and redacted diagnostics.

No ASP.NET host wiring, route, runtime registration, response serialization,
real request, network call or UI is added.
