# ADR 0140: Hashed server-owned Google callback correlation

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The strict callback-query parser intentionally does not accept an attempt ID
from query data. A future browser callback still needs a short-lived,
server-owned way to recover that ID without making malformed queries destroy a
valid attempt or allowing replay to exchange twice.

## Decision

Extend only the internal bounded in-memory reference store with an optional
callback-correlation reference. The borrowed reference is exactly one canonical
256-bit base64url value. It is SHA-256 hashed before insertion; raw bytes are
never retained. Attempt state, provider verifier and correlation hash are added
atomically under the same bound and lock, and correlation hashes are unique.

Resolution receives the browser reference outside query data, validates and
hashes it, compares hashes in fixed time and returns only the opaque attempt ID.
Resolution is deliberately non-consuming: a forged reference, malformed query
or wrong state cannot deny a later exact callback. The underlying attempt
consume remains the one replay winner. Successful completion, denial, expiry,
pruning or disposal removes the entry and clears its verifier and correlation
hash.

The owned callback-flow composition can now bind a resolved attempt ID to the
strict decoded-query parser before invoking the reviewed callback coordinator.

## Consequences

Focused tests cover exact repeated resolution before completion, forged
references, expiry, invalid/disposed references, duplicate atomicity,
cancellation, malformed-query retry, verified completion and replay. No raw
cookie is created or persisted, and no HTTP cookie policy, route, request
adapter, distributed store, network call, migration or App/Agent reference is
added. The in-memory implementation remains test/reference-only.
