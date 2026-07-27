# ADR 0134: Bounded single-flight Google JWKS cache

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Local signature verification needs a fresh key snapshot without fetching keys
for every token. Concurrent cold or expired lookups must not create a refresh
stampede, and a failed refresh must never re-enable an expired snapshot.

## Decision

Add an unregistered JWKS source returning an owned copy of at most 64 KiB and a
closed success/unavailable outcome. Successful freshness is bounded from one
minute through 24 hours; inconsistent source results fail closed.

Add an in-memory cache using an injected `TimeProvider`. Fresh immutable
snapshots are shared. Cold and expired concurrent callers share one refresh;
caller cancellation stops only that wait and cannot cancel the refresh needed
by other callers. Expiry is exclusive, observed time is monotonic inside the
cache, and malformed/unavailable refreshes never serve stale keys. A cached
verifier delegates only fresh snapshots to the local `RS256` verifier.

## Consequences

Fake source and fake clock tests cover exact expiry, concurrent refresh,
cancelled waiters, retries, clock rollback, malformed documents and token-free
verification. No HTTP client, network request, persistent cache, route or
runtime registration was added. A future source remains responsible for a
fixed HTTPS endpoint, explicit timeout, cancellation, redirect rejection and
bounded response reads.
