# ADR 0161: Staged password credential lease

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

Registration and password recovery previously received a newly created opaque
password reference before the account/credential mutation was known to succeed.
Address races, rejected recovery proofs, or writer failure could therefore
leave an unused reference in a future password service.

## Decision

Introduce an internal staged password-credential lease. Its factory owns
password processing and exposes only a validated opaque reference. Disposal
rolls the staged reference back unless a successful domain mutation transfers
ownership through an idempotent, non-throwing `Commit` edge. Registration now
commits only after the atomic account-plus-credential writer reports registered
or exact replay. An owned recovery wrapper commits only after password
replacement or exact replay; every other result rolls back. Both raw password
and presented proof token remain coordinator-owned and are disposed on every
path.

## Consequences

The 20 affected registration and recovery cases pass, including concurrent
address losers, writer failure, wrong proof, disabled readiness, factory
cancellation, commit, rollback, and disposal. Four new cases specifically cover
owned recovery lease lifecycle. The lease has fake implementations only; its
production durable staging/crash-recovery design remains deferred. No password
algorithm, persistence adapter, migration, route, runtime registration,
session, or UI is added.
