# ADR 0159: Owned email verification completion

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Prepared verification proofs store only a digest. Completing verification must
therefore hash one presented raw token, bind it to the exact proof and
credential revision, and consume it through the atomic repository without
retaining the raw value.

## Decision

Add an internal unregistered completion coordinator over the existing fake
proof hasher and atomic email credential repository. It owns and disposes the
presented token, requires the exact credential ID, proof ID, expected revision,
and UTC consumption time, then submits only the canonical digest. Successful
verification and exact replay are accepted; wrong tokens, stale revisions, and
all other domain failures share one generic public authentication failure.
Unavailable dependencies remain internal and fail closed.

## Consequences

Focused tests cover exact success, concurrent one-winner consumption,
idempotent replay, wrong-token/stale-revision parity, disabled readiness, hash
failure, validation, cancellation, and token disposal. No token parser, sender,
password algorithm, persistence adapter, route, runtime registration, session,
or UI is added.
