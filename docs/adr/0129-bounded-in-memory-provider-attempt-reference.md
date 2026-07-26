# ADR 0129: Bounded in-memory provider-attempt reference adapter

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The provider-attempt port requires evidence that compare-and-consume can have
one winner and that transient provider PKCE verifier bytes have a controlled
lifetime. A durable implementation or migration is premature before the
callback/token-exchange boundary is reviewed.

## Decision

Add an internal, unregistered in-memory reference adapter capped at 128
attempts. Insertion validates the complete state and copies only an RFC 7636
bounded verifier into owned memory. Attempt IDs and transient-secret references
must be unique.

All mutation is serialized. Concurrent exact callback consumption has one
winner; cancellation is checked before mutation. The verifier can be copied
out exactly once only after successful consumption. Expiry, pruning, successful
take and store disposal remove entries and zero their owned buffers. A short
destination does not destroy the verifier. Diagnostics reveal only count and
lifecycle state.

## Consequences

Atomic and zeroization behavior is executable without persistence or network
access. This adapter is not registered and is not a production multi-instance
store. No migration, route, token exchange or credential was added.
