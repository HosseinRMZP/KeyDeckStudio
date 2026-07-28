# ADR 0160: Owned email password recovery flow

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The email verification flow established digest-only one-use proofs, but
password recovery requires a distinct purpose, a verified address, and an exact
opaque replacement password reference.

## Decision

Add separate internal unregistered recovery preparation and completion
coordinators while reusing the reviewed owned-token, hashing, reservation, and
atomic credential ports. Preparation is allowed only for a verified canonical
address, persists a 30-minute `RecoverPassword` digest, commits only after fake
delivery acceptance, and otherwise rolls back. Completion owns and disposes the
presented token, submits only its digest with the exact proof ID and credential
revision, and requires a different validated opaque password reference.
Missing, unverified, wrong-token, stale-revision, and other rejected states do
not reveal account facts through public results.

## Consequences

Fourteen focused fake/in-memory cases cover preparation, no-op parity,
purpose separation, active-proof suppression, rollback, exact replacement,
concurrent one-winner consumption, idempotent replay, wrong/stale parity,
unchanged-password rejection, readiness, cancellation, and token disposal. No
password algorithm, sender, production persistence, migration, route, runtime
registration, session, or UI is added.
