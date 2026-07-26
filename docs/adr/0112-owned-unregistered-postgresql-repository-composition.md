# ADR 0112: Owned unregistered PostgreSQL repository composition

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

The hardened unopened Npgsql data source and complete repository composition
need one explicit shared lifetime before any future readiness probe can safely
use them.

## Decision

Add an unregistered async-disposable composition in the Community API assembly.
It takes ownership of one live unopened data-source handle, creates contexts
through the existing hardened options and exposes the complete repository.

The internal context factory checks the shared lifetime before every context
creation. Disposal atomically prevents new contexts and releases provider-owned
credential state exactly once. Repository access and captured repository calls
fail with `ObjectDisposedException` after disposal. Diagnostics remain redacted.

## Consequences

The future repository has one auditable ownership boundary without opening a
connection or registering services. Real PostgreSQL schema/read/write
acceptance and readiness evidence remain blocked on an explicitly supplied
test deployment.
