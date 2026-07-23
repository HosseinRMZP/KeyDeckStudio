# ADR 0098: Provider-neutral Community Identity model

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

The existing Identity repository contract has only test-local storage. A future
PostgreSQL adapter needs reviewed relational metadata before adding a provider,
connection, migration or deployment secret.

## Decision

Add a separate `KeyDeckStudio.Community.Persistence` project containing only an
EF Core relational model. Five tables represent accounts/security version,
exact issuer-subject identities, sessions, hashed refresh-token records and
hashed one-time authorization codes.

Issuer/subject, token hash, code hash, redirect, state/nonce hashes and S256
challenge have explicit bounds. Exact identity, token hash, code hash and
token-family uniqueness are indexed. Every mutable row has an optimistic
revision, and every relationship uses restricted deletion. No plaintext
credential property exists.

No database provider, connection string/reference resolver, migration, seed,
repository implementation or runtime registration is added.

## Consequences

Relational shape can be reviewed and tested without contacting a database.
PostgreSQL-specific types, collation, migration SQL and transaction behavior
remain a separate milestone and cannot be inferred from this model alone.
