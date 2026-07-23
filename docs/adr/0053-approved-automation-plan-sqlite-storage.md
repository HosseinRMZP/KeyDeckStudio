# ADR 0053: Approved automation plan SQLite storage

- Status: Accepted for staged Phase 2A implementation
- Date: 2026-07-23

## Context

ADR 0052 defined an approved raw-prompt-free snapshot and optimistic repository contract. The
first concrete adapter must preserve the existing Phase 1 tables, remain outside App/Agent runtime
registration, reject corrupt local rows, and keep exact retry behavior transactional.

## Decision

Add one independent `AutomationPlans` table through an additive EF Core migration. Relational
columns hold plan identity, schema version, optimistic revision, last operation identity and UTC
update time. The bounded approved-plan payload is stored as version-one JSON with a 32 KiB limit.
The payload contains only the approved trigger, typed steps, opaque resource references, execution
policy, derived permissions, safe warnings and approval time. It cannot contain raw intent text,
provider summary or confidence.

The repository uses a database transaction and EF revision concurrency token. It delegates state
decisions to the shared optimistic transition, handles exact replay and conflicts without mutation,
and re-evaluates a competing write only for concurrency or insert-constraint races. Serialization
and loading use fixed depth, exact property names, unknown-member rejection, duplicate-property
rejection, metadata checks and domain revalidation. Corrupt rows throw a safe `InvalidDataException`
and never become executable configuration.

This adapter is not registered in dependency injection and is not reachable from the App or Agent
in this slice.

## Consequences

- Existing Phase 1 bindings, profiles and layers survive the additive migration unchanged.
- Restart restores approved plans without retaining the original natural-language request.
- Later schemas require an explicit version migration and compatibility tests.
- App/Agent IPC, approval UI and runtime conversion remain separate later slices.
