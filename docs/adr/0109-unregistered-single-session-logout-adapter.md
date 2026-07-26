# ADR 0109: Unregistered single-session logout adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

Single-session logout must revoke the exact session and every hashed token in
its family as one idempotent operation.

## Decision

Add a narrow unregistered EF adapter using a serializable transaction. It
validates before context creation, returns null for a missing session, caps the
family at 128 tokens, revalidates all rows and composes the existing pure
`Logout` and `RevokeFamily` transitions.

Only changed session/token rows receive revision increments. Repeated logout is
an idempotent success without further revision changes. Invalid timelines,
oversized state, revision overflow and concurrency failures roll back all
changes.

## Consequences

Single-session logout now has bounded atomic relational behavior without a
route, production registration, plaintext token or deployment connection.
