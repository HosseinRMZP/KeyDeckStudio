# ADR 0061: Strict local playlist SQLite storage

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The playlist aggregate is inert and immutable, but it must survive restart without weakening its
bounds, operation replay or optimistic revision semantics. SQLite rows and JSON payloads remain
untrusted input and an additive migration must preserve Phase 1 state.

## Decision

Add an unregistered `LocalMediaPlaylistRepository` and additive
`202607230003_AddLocalMediaPlaylists` migration. Store identity, schema version, concurrency-token
revision and update time relationally; store only the bounded playlist snapshot in a strict
version-one JSON payload capped at 65,536 characters. Reject unknown or duplicate properties,
invalid enums, mismatched timestamps, invalid opaque references, excessive items/operations and
all other domain violations on every load.

Create and mutation writes use short transactions. Mutations run through the pure transition and
EF optimistic concurrency; a race reloads current state and reevaluates replay/conflict semantics.
A competing create is likewise reevaluated after its unique-key conflict. Keep the adapter outside
production dependency injection, runtime, IPC and UI.

## Consequences

- Playlist order, revision and recent idempotency window survive restart.
- Corrupt local rows fail closed rather than producing a partially trusted playlist.
- The migration leaves existing bindings, profiles, approved plans and settings untouched.
- Listing, deletion, playback and App/Agent wiring remain later slices.
