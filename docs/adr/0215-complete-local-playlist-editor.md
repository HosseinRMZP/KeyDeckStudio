# ADR 0215: Complete local playlist editing

- Status: Accepted for the local desktop product
- Date: 2026-07-30
- Depends on: ADRs 0060, 0061 and 0214

## Context

The first playlist UI could create a mixed playlist and append selected media,
but it could not inspect or correct the resulting order. Users also needed a
safe way to rename or remove a playlist without allowing a stale screen to
overwrite newer persisted work.

## Decision

Display every ordered playlist item using its validated opaque media reference
and the current controlled-catalog display name when available. Expose the
aggregate's existing exact-revision rename, remove and reorder transitions
through the desktop editor.

Add repository deletion with a required positive expected revision. SQLite
performs deletion with one identity-and-revision predicate and distinguishes
deleted, revision-conflict and missing outcomes. The App removes a playlist
from its visible collection only after the repository reports deletion.

Do not connect playlist items to key assignment in this increment. The current
audio binding action stores a filesystem path while playlist items intentionally
store only controlled opaque references. That mismatch must be resolved with a
reference-based action and reviewed resolution boundary rather than leaking a
private catalog path into the UI.

## Consequences

Local playlist organization is now complete and persists across restart.
Optimistic concurrency remains authoritative for every mutation and deletion.

No media is automatically played, and no playlist execution, Driver, route,
online runtime, response serialization, profile upload or publishing is added.
