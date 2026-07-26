# ADR 0102: Hardened unopened PostgreSQL data source

- Status: Accepted; revocation requirement superseded by ADR 0115
- Date: 2026-07-24

## Context

The offline migration and protected-reference resolver do not yet define how
untrusted resolved bytes may configure Npgsql. Provider defaults permit
unencrypted fallback unless explicitly hardened.

## Decision

An unregistered API composition factory accepts the owned protected bytes and
strict deployment intent. The protected payload may contain only one DNS host,
port, bounded database/user names and password. Local/IP/multi-host targets and
every provider/security/path/option override are rejected.

The factory overrides TLS to `VerifyFull`, enables certificate revocation,
disables GSS encryption, disables sensitive parameter logging and detailed
server errors, enables reset-on-close, disables ambient
transaction enlistment/load balancing/auto-prepare and applies fixed connection
and cancellation timeouts plus reviewed command/pool bounds.

It returns a disposable handle around a configured but unopened data source.
Temporary byte storage is zeroed and diagnostics expose no host, identity or
credential. Provider-owned credential state remains until handle disposal.
Production does not register or invoke the factory.

## Consequences

Future repository composition has one hardened connection boundary. This slice
does not resolve a real secret, open a network connection, apply a migration,
seed data, register a repository, claim readiness or expose an account route.
