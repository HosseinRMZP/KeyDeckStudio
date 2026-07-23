# ADR 0101: Offline PostgreSQL Identity migration

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24
- Supersedes: ADR 0098 only where it deferred provider-specific metadata

## Context

The reviewed five-table relational model and protected deployment boundaries
are complete. PostgreSQL-specific types, identifier behavior and migration
shape must be fixed before repository operations can be implemented.

## Decision

Pin stable `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.3 alongside EF Core
10.0.10. Add one generated initial migration and snapshot for the five reviewed
Identity tables. A design-time factory selects Npgsql without a connection
string, so migration generation and SQL inspection remain offline.

Automated tests discover exactly one migration, generate SQL without opening a
database, verify five tables, PostgreSQL types, explicit string bounds, exact
unique security indexes, restricted foreign keys, no seed statements, no
credential material and no model/snapshot drift.

## Consequences

The persistence assembly now carries a PostgreSQL provider dependency and
offline migration metadata. It still has no connection string, secret
resolution, database I/O, seed, repository implementation, runtime
registration, schema-readiness claim or account/token endpoint.
