# ADR 0108: Unregistered token-family revocation adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

Logout and security events require one idempotent operation that revokes the
matching session and every hashed refresh-token record in a family.

## Decision

Add an unregistered EF implementation of `ITokenFamilyRevoker` using a
serializable transaction. It validates before context creation, loads at most
65 sessions and 129 token records, rejects snapshots beyond the existing
64/128 policy limits, revalidates every row and delegates timestamps to
`SessionLifecycleTransitions.RevokeFamily`.

Only rows whose revocation timestamp changes receive an optimistic revision
increment. Repeated or missing-family requests are no-op successes. Revision
overflow, invalid timelines, concurrency failures and oversized persisted
state fail closed and roll back the whole transaction.

## Consequences

Token-family revocation has bounded, idempotent relational behavior without
plaintext tokens, API registration or deployment-database access.
