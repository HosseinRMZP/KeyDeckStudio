# ADR 0176: Protected-reference authenticated sign-in builder

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The higher authenticated sign-in composition accepted already imported signing
and refresh-hash key handles. The existing protected-key token-service builder
resolved those handles safely, but returned a lower-level service and did not
capture the repository-backed email reader before repository ownership moved.

## Decision

Add one internal, unregistered builder that captures the repository reader,
then delegates distinct signing and refresh-hash reference resolution to the
existing bounded token-service builder. Success wraps the owned token service
and captured reader in the higher authenticated sign-in composition.

Operational failure or cancellation releases the unopened repository, resolved
secrets and every partial key or composition. Programmer-invalid inputs remain
rejected before repository ownership transfers. Result diagnostics expose only
the closed failure category and whether a composition is present.

## Consequences

Eight generated-payload and fake-authentication cases cover success, generic
authentication rejection without a repository connection, missing or malformed
keys, composition failure, cancellation, invalid input ownership and redacted
diagnostics.

No reference is registered in production. No route, runtime registration,
response serialization, authentication host or UI is added.
