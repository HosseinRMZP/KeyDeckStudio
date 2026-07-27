# ADR 0154: Pure email credential transitions

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The disabled email security contracts defined canonical identity, opaque
password references, and hashed recovery ownership, but did not define atomic
registration, verification, or password-recovery state changes.

## Decision

Add pure exact-revision transitions around an email credential aggregate.
Registration creates revision one with an unverified address and supports only
exact idempotent replay. Verification and recovery require a purpose-bound,
credential-owned, unexpired, unconsumed proof whose canonical digest matches in
fixed time. Successful consumption increments the revision, updates the exact
timeline, and consumes the proof once. Recovery additionally requires an
already verified address and a different opaque password reference.

## Consequences

Focused tests cover exact replay, address collision, purpose/owner separation,
fixed proof matching, expiry, consumption, stale revision, verified-address
requirements, password replacement, redacted diagnostics, and generic public
failure. No password implementation, email sender, persistence, migration,
route, runtime registration, or UI is added.
