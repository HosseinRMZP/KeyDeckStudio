# ADR 0025: Allowlisted account-data export workflow

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

An account export can become a credential or cross-user data leak if future
collection starts from broad storage tables or an implicit denylist.

## Decision

Use a recently authenticated, expiring and revisioned owner workflow. Record a
bounded allowlist manifest before future collection. Every manifest must also
name all mandatory exclusions: credentials, token hashes, secrets, internal
abuse signals and other users' data. Snapshot category lists and keep workflow
state free of artifact paths, URLs and exported values.

## Consequences

Future collectors may read only the categories in the accepted manifest and
must preserve ownership boundaries. Replay, expiry, cancellation and completion
are deterministic. This phase adds contracts, validation and pure tests only;
it generates no archive, performs no data query and exposes no download.
