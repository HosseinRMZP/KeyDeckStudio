# ADR 0110: Unregistered account-wide logout adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

Account-wide logout must advance the monotonic account security state and
revoke every bounded session and hashed-token family atomically.

## Decision

Add a narrow unregistered EF adapter using a serializable transaction. It
validates before context creation, returns null for a missing account, caps
sessions at 64 and tokens at 128 per family/8192 total, revalidates all rows and
delegates state changes to the existing `LogoutAll` and `RevokeFamily`
transitions.

The account security version and revision advance on every accepted logout-all.
Session/token revisions advance only when their revocation timestamp changes.
Invalid timelines, oversized state, overflow and concurrency failures roll back
the complete account operation.

## Consequences

Account-wide logout has bounded atomic relational behavior without runtime
registration, routes, plaintext credentials or deployment-database access.
