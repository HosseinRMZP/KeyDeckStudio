# ADR 0184: Four-reference authenticated Google callback builder

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The final protected-reference callback bootstrap accepted an already-owned
Google callback flow. Constructing that flow separately could omit reference
distinctness or lose the fixed-endpoint HTTP handler lifetime.

## Decision

Add one internal builder that requires distinct provider-registration,
connection, signing-key and refresh-hash-key references. It constructs the
existing owned callback flow with two injected fixed-endpoint handlers, then
delegates persistence and token-key resolution to the final authenticated
callback request bootstrap.

The builder takes ownership of both handlers after argument admission. Invalid
persistence intent or reference relationships release them before resolution.
Callback-flow construction owns and releases them on timeout or configuration
failure. Once constructed, every later failure or cancellation releases them
through the callback flow alongside all partial sign-in resources. Independent
registration, token, JWKS, connection and key timeout policies remain enforced
by their existing boundaries.

## Consequences

Nine generated-key and fake-HTTP cases cover successful ownership transfer,
closed callback without HTTP or database access, invalid persistence, all
registration-reference collisions, invalid callback timeout, missing
connection and cancellation. All handlers are released exactly by the owning
path.

No default network client, real HTTP request, ASP.NET host wiring, route,
runtime registration, response serialization or UI is added.
