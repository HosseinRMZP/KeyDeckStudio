# ADR 0163: Owned refresh-credential bootstrap lease

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The provider-neutral bootstrap persisted only pre-hashed refresh metadata. A
future authenticated response must also receive the matching raw credential,
but those bytes must not be exposed before the atomic session write succeeds or
remain in memory after any rejected path.

## Decision

Add an internal staged lease that owns both the pre-hashed bootstrap material
and a disposable raw refresh credential. An unregistered coordinator validates
the credential length and material, invokes the existing atomic writer, commits
the lease only after `Created` or exact `AlreadyApplied`, and transfers the
committed lease into an owned result. The result exposes only length and
caller-supplied-buffer copy operations and clears the credential when disposed.

Inactive or changed accounts, malformed material, collisions, writer failure,
unknown outcomes, and cancellation do not transfer ownership; the lease is
disposed and its raw bytes are cleared. Lease commit is required to be
idempotent and non-throwing. Only fake factories, leases, credentials, and
writers exist.

## Consequences

Eleven focused cases cover successful transfer, idempotent disposal and
zeroization, rollback, account mismatch, invalid credential length, inactive
states, cancellation, exact replay, and redacted diagnostics. No credential
generator implementation, password algorithm, persistence adapter, migration,
route, runtime registration, or UI is added.
