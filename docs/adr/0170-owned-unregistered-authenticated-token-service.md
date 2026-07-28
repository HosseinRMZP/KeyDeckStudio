# ADR 0170: Owned unregistered authenticated-token service

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The CSPRNG refresh factory, canonical access-token issuer, atomic session
writer and account-security reader existed as isolated unregistered seams. A
future authentication flow needs one owner that cannot outlive its repository
or signing/hash keys.

## Decision

Compose those seams behind one internal, unregistered service. The service
serializes creation against disposal, transfers access and refresh bytes only
after the atomic writer accepts the exact account/session command, and owns the
repository composition plus both non-exporting key handles.

Add an optional expiry property to the existing issuance result while
preserving its positional constructor. The canonical issuer sets that property
to the exact signed claim, allowing the owned adapter to reuse the actual
expiry instead of duplicating clock calculations.

## Consequences

Ten generated-key fake/unopened-repository cases cover exact HMAC persistence,
valid
ES256 output, closed writer/security failures, cancellation, dual-credential
cleanup, owned dependency disposal and redacted diagnostics. The existing
issuance and owned-adapter suites verify the additive expiry contract.

No protected reference is resolved. No route, service registration, response
serialization, account flow or UI can reach this composition.
