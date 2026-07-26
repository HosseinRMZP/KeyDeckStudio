# ADR 0121: Explicit Credential Manager and PostgreSQL acceptance

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

Fake-native tests prove memory and ownership behavior but cannot prove that the
current-user Credential Manager adapter, protected resolver, hardened Npgsql
factory, migration probe and evidence coordinator compose correctly on real
Windows and remote TLS PostgreSQL.

## Decision

Add one explicit opt-in acceptance test. It requires a restricted temporary
Neon connection supplied only through a process environment value, creates
three unique session-persistent generic credentials, and reads them solely
through the production Credential Manager adapter.

The test proves unopened repository bootstrap, applies the reviewed migration,
and obtains exact current schema/reference evidence. Its `finally` block
deletes all three exact credential targets, clears managed secret arrays and
resets the remote `public` schema. Normal test runs skip it.

## Consequences

Real Windows/native/TLS composition is now evidenced without persistent local
credentials or schema. The test does not validate signing-key or Google
registration payload semantics and does not register the source, enable
Identity, or map routes.
