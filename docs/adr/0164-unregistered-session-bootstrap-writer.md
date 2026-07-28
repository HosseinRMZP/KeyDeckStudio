# ADR 0164: Unregistered atomic session-bootstrap writer

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-28

## Context

The authenticated-session bootstrap had only a fake atomic writer. The existing
relational model already contains account, session, and hashed refresh-token
tables, but writing the session and first refresh record separately would
violate the bootstrap contract.

## Decision

Add one narrow internal EF adapter implementing the bootstrap writer. It
validates before context creation, runs inside a serializable transaction,
revalidates and exactly compares the active account snapshot, checks session
ID, unique family, refresh-record ID, and unique hash collisions, and enforces
the existing 64-session account bound.

Exact persisted session and refresh records return `AlreadyApplied`; any
partial or conflicting match returns `Conflict`. New rows both start at
revision zero and commit together. PostgreSQL serialization/deadlock aborts use
the existing three-attempt bounded retry policy. The Identity assembly grants
friend access only to the trusted persistence and test assemblies so the
disabled internal port does not become a public API.

## Consequences

Nine SQLite relational tests cover atomic creation, exact replay, changed
account rejection, ID/hash collisions, injected refresh failure rollback, the
session bound, validation, and cancellation. No model or migration changes
were needed. The adapter remains unregistered and is not exposed by the owned
repository composition, an API route, App, Agent, or UI.
