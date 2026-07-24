# ADR 0106: Unregistered refresh-token rotation adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

Refresh rotation must update the current hashed record and insert its pre-hashed
successor atomically while preserving the existing pure transition decisions
and optimistic concurrency state.

## Decision

Add a narrow unregistered EF adapter using a serializable transaction. It
validates the command before context creation, revalidates the current
persisted record, delegates all family/session, expiry, reuse and successor
checks to `SessionLifecycleTransitions`, and writes only for `Rotated`.

Before commit it rejects successor ID or hash collisions, increments the
current row revision with overflow protection, points it to the successor and
inserts the successor at revision zero. EF's concurrency token and database
constraints remain authoritative; failures roll back both changes.

## Consequences

Hashed refresh-token rotation now has tested relational atomicity and
idempotent closed outcomes. Plaintext tokens, generation, endpoints,
production composition and deployment-database access remain absent.
