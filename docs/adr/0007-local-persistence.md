# ADR 0007: SQLite persistence and explicit data-root override

- Status: Accepted
- Date: 2026-07-17

## Context

Phase 1 must preserve a selected device and binding after App/Agent restart. Later phases need relational lookup plus versioned action-graph data. Development and acceptance tests must not read or modify the user's production profile, and this run may not change files outside the repository.

## Decision

Use EF Core with SQLite for local state. Phase 1 stores the selected fingerprint and exact Notepad binding as relational values. A later general action graph may use bounded, versioned, validated JSON where that avoids premature table complexity, but no such loader is enabled in Phase 1. Commit migrations to the repository and apply them through a controlled startup path with actionable failure reporting.

Resolve the data root once at composition time:

1. if `KEYDECKSTUDIO_DATA_ROOT` is non-empty, require a fully qualified path, canonicalize it, and use it as an explicit test/diagnostic override;
2. otherwise use `%LOCALAPPDATA%\KeyDeckStudio`.

The Phase 0/1 verification scripts compute an absolute override below `.artifacts/manual-data` inside the repository. Tests use unique children below their repository-local output and clean up only the exact directory each test created. Generated databases, journals, backups, and logs are not committed.

The Agent is the single durable writer. Writes are transactional. Loaded Phase 1 rows are schema- and domain-validated before activation; corruption does not become executable configuration. Raw keystroke history and plaintext secrets are never persisted.

## Consequences

- SQLite provides atomic local durability and migration support without a server.
- EF Core adds package/startup cost but keeps persistence behind testable ports.
- Future JSON action data will require explicit versions, size limits, migrations, and validation before that storage format is introduced.
- An environment override is powerful. Phase 1 does not display the effective root in the UI, so repository launch scripts and the manual procedure must make the override explicit; production launchers must not set it accidentally.
- Backup/restore and broader history retention are later features, but schema choices must not preclude them.
