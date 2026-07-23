# ADR 0104: Bounded Identity repository reader

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

The create-or-link transaction can write the first two Identity tables, while
the existing `IIdentityRepositoryReader` contract still has no relational
adapter. Reads must treat persisted rows as untrusted and must not return
unbounded session or token-family collections.

## Decision

Add an unregistered EF implementation of the existing reader contract. Account
and issuer/subject queries are exact and no-tracking. Session and token-family
queries retrieve at most 65 rows, reject more than the supported 64, validate
every mapped domain record, then sort the bounded result by creation time and
opaque ID. IDs and identity keys are validated before context creation, and
pre-cancelled calls perform no database work.

Entity/domain conversion is centralized in an internal mapper shared with the
create-or-link adapter. Provider-translatable filtering and bounds stay on the
server; only the already-bounded deterministic ordering occurs in memory.

## Consequences

The complete read port has relational behavior without runtime registration or
a deployment connection. Invalid or oversized persisted data fails closed.
Write operations other than create-or-link, production composition, readiness
and account endpoints remain unavailable.
