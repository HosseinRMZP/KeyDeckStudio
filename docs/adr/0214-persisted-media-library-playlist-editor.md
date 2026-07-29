# ADR 0214: Restore local media and expose persisted playlist creation

- Status: Accepted for the local desktop product
- Date: 2026-07-30
- Depends on: ADRs 0055, 0056, 0060, 0061 and 0213

## Context

Controlled media import was user-visible, but restarting the App left the page
empty and the existing persisted playlist aggregate had no desktop entry
point. A useful local product needs to restore its validated library and let a
user organize imported sounds and video memes without implying online
publishing or automatic execution.

## Decision

Add bounded catalog enumeration to the audio and video application contracts.
The filesystem adapters enumerate only opaque repository-owned entries,
revalidate every candidate through the existing strict read path, skip corrupt
or inaccessible entries and return at most 1,000 assets newest-first.

Add bounded playlist enumeration to the repository contract and SQLite
adapter. It returns at most 256 validated aggregates newest-first. Listing an
as-yet-uninitialized local database returns an empty collection so App startup
does not take migration ownership away from the Agent.

The desktop Media Library initializes from those three sources. It exposes
creation of a persisted mixed playlist and addition of the selected validated
audio or video reference using the existing exact-revision mutation. No media
is played automatically.

Repository-backed media initialization is skipped for explicit `--smoke-*`
process probes. Those probes verify App/Agent lifecycle in isolated temporary
roots and must not introduce an unrelated SQLite pool into their cleanup.
Normal product startup always initializes the library.

## Consequences

Imported media and created playlists survive restart. The UI displays only
validated controlled-catalog metadata and opaque references continue to be the
playlist trust boundary.

Rename, remove, reorder, delete and item inspection are specified by ADR 0215.
Connection to key assignment still requires a controlled-reference action
because the existing audio action carries a filesystem path. This decision
adds no Driver, route, online runtime, response serialization, profile upload,
publishing or automatic playback.
