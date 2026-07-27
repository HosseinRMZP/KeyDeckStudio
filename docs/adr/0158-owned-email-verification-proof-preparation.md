# ADR 0158: Owned email verification proof preparation

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

An unverified email credential needs a one-use verification proof without
persisting or returning the raw token. Proof storage and delivery preparation
also need a rollback boundary so a failed fake delivery does not leave an
active unusable proof.

## Decision

Add an internal unregistered coordinator over fake token-source, hashing,
reservation-store, and delivery ports. A generated 32–128-byte owned token is
hashed to the existing canonical SHA-256 digest contract. Only the digest,
proof ID, credential owner, purpose, and bounded 30-minute timeline enter the
reservation. Delivery receives the borrowed token only while the coordinator
owns it. Successful delivery commits the reservation; every other path rolls
it back and disposes the token. Missing and already verified addresses perform
no token work and share the same accepted public response.

## Consequences

Focused tests cover success, non-enumerating no-op behavior, disabled readiness,
hash failure, an existing active proof, delivery failure, commit failure,
cancellation, rollback, and raw-token disposal. The reservation/delivery ports
have fake implementations only; no sender, random generator, hash adapter,
production persistence, route, runtime registration, session, or UI is added.
