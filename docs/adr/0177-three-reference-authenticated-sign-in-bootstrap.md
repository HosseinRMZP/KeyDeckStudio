# ADR 0177: Three-reference authenticated sign-in bootstrap

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The unopened repository bootstrap and protected-key authenticated sign-in
builder were separate. A future disabled owner needs one closed operation that
can resolve the connection, signing and refresh-hash references without
allowing late validation failure to strand an owned repository or partial key.

## Decision

Add one internal, unregistered bootstrap that validates the persistence intent,
three pairwise-distinct references and both independent resolution timeouts
before resolving anything. It first delegates connection resolution to the
existing unopened repository bootstrap, then transfers the resulting repository
to the protected-key sign-in builder.

Resolution order is connection, signing and refresh-hash. Existing independent
bounds remain unchanged. Operational failure and cancellation release every
resolved secret, data-source handle, repository, key and partial composition.
The result exposes only one closed failure category and optional composition.

## Consequences

Thirteen generated-payload and fake-authentication cases cover exact resolution
order, unopened success, generic rejected authentication, every staged failure,
pairwise reference collision, pre-resolution timeout validation, key-stage
cancellation and redacted diagnostics.

No connection is opened and no reference is registered in production. No
route, runtime registration, response serialization, authentication host or UI
is added.
