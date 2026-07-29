# ADR 0185: Owned Google preparation and authenticated callback composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The final authenticated callback request composition owned the complete
callback lifetime but did not expose authorization-attempt preparation. A
separate preparation owner would split the in-memory attempt store and make
correlation completion impossible.

## Decision

Add an internal async preparation port over the existing callback flow and
delegate it through the owned Google callback-to-sign-in composition. Add one
higher composition that exposes preparation and bounded authenticated callback
completion under a single operation/disposal gate.

The higher composition owns only the callback request composition. Its
preparation port is a borrowed reference to the same nested callback flow and
is cleared before owned disposal. Preparation and completion are serialized
with each other and with disposal. The returned preparation result and browser
correlation reference transfer to the caller and are never disposed by the
composition.

The four-reference builder now accepts a deterministic entropy port and returns
this higher composition. It constructs and transfers the same callback flow to
both entries without creating a second owner.

## Consequences

Eight fake-flow cases cover preparation and callback forwarding, browser and
correlation ownership, mutual exclusion, disposal waiting, cancellation,
idempotent and exceptional disposal, use after disposal and redacted
diagnostics. The generated-key builder case also executes real preparation with
deterministic entropy and fake HTTP, producing no network request.

No ASP.NET host wiring, route, runtime registration, response serialization,
real authentication, network request or UI is added.
