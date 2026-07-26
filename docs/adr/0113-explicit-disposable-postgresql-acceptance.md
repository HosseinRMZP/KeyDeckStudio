# ADR 0113: Explicit disposable PostgreSQL acceptance

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

The reviewed PostgreSQL migration and unregistered Identity repository had only
offline SQL-shape and SQLite relational coverage. Real provider behavior,
migration application, transaction rollback and concurrent unique-link
enforcement needed isolated evidence without enabling Community runtime routes
or weakening the hardened production data-source policy.

## Decision

Add one explicit integration test that runs only when invoked deliberately with
a test-only connection environment variable. It rejects every target except
the exact `keydeck_acceptance` database on IPv4 loopback with TLS disabled.
The external harness must create an empty disposable PostgreSQL instance and
destroy it after the run.

The test applies the reviewed migration, checks migration convergence and the
five Identity tables, then exercises exact read/write, rollback and concurrent
issuer/subject uniqueness through the composed unregistered repository.
Credentials are never logged or persisted.

This test-only loopback connection does not use or weaken the hardened
production data-source factory. Its TLS/hostname verification remains a
separate deployment acceptance requirement.

## Consequences

Real PostgreSQL schema and transactional semantics can be reproduced without
installing PostgreSQL, registering App/Agent services or exposing account
routes. A disposable local container cannot prove production certificate trust,
so end-to-end TLS/hostname acceptance remains pending for a reviewed
DNS-addressed deployment with a trusted certificate.
