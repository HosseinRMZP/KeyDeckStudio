# ADR 0060: Inert local media playlist aggregate

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Local media needs reusable ordered groups before playlist playback or UI can be reviewed. A mutable
list without bounds, typed references or optimistic concurrency could silently lose reorder edits,
accept cross-kind content, or duplicate a retried operation.

## Decision

Add an immutable local playlist aggregate with Audio, Video and Mixed kinds, a 64-character name,
at most 100 ordered items, exact opaque `aud_`/`vid_` references and distinct item identities so a
media asset may intentionally appear more than once. Every snapshot has a positive revision, UTC
timestamps and a bounded window of 32 recent operation IDs.

Add a persistence-neutral repository contract and pure transitions for create, rename, append,
remove and reorder. Mutations require an expected revision and operation ID. A recent replay returns
the current snapshot without another effect, a stale revision conflicts, and malformed, missing-item
or capacity cases fail closed. The first slice adds no database adapter, playback, DI, IPC or UI.

## Consequences

- Ordering and replay behavior are testable before storage or runtime wiring.
- Audio/video typed playlists reject mismatched references; Mixed accepts either supported kind.
- The bounded replay window is part of the future persisted compatibility contract.
- Duplicate, shuffle, loop and playlist execution remain later explicit transitions/actions.
