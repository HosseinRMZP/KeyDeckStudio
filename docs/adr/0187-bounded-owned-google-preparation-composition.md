# ADR 0187: Bounded owned Google preparation composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The framework-neutral preparation adapter applied the complete outer request
policy, but the final owned preparation-and-authenticated-callback composition
still retained and invoked the raw preparation port. Builder-created callers
could therefore reach preparation at that boundary without the adapter.

## Decision

The final composition retains a
`CommunityGoogleAuthorizationPreparationRequestAdapter` rather than the raw
preparation port. Both constructors create the adapter over the same borrowed
flow that backs the owned callback composition. The existing operation gate
continues to serialize preparation, authenticated callback completion and
disposal.

Invalid preparation and non-cancellation dependency failures return the same
generic missing result before any downstream state mutation. Caller
cancellation propagates. Successful preparation results and browser correlation
references transfer unchanged to the caller. Disposal clears the adapter
reference before releasing the owned callback lifetime.

## Consequences

The composition suite now has ten fake-flow cases, including invalid input that
never reaches the shared flow and dependency failure that returns a generic
missing result. The final builder-created preparation path is bounded by
construction while retaining one shared flow and disposal gate.

No ASP.NET host wiring, route, runtime registration, response serialization,
network request or UI is added.
