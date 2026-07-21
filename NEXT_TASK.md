# Next task

## Objective

Add disabled server-owned eligibility evidence for SoundClip references before
they can be retained by a private Soundboard draft.

## First scope

- Bind each reference to an exact processed-media asset ID, owner and revision.
- Require `SoundClip`, `Private`, moderation `Pending`, and a usable processed
  asset snapshot owned by the exact Soundboard owner.
- Reject missing, stale, mixed-owner, duplicate or non-SoundClip evidence.
- Snapshot mutable evidence collections and preserve deterministic replay.

## Acceptance criteria

- Client-declared asset type alone cannot authorize collection membership.
- Stale or mismatched evidence fails closed without changing the Soundboard.
- Contracts contain no bytes, paths, URLs, credentials or playback authority.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Playback, sharing, publication, discovery, routes, database, network, storage
  and UI.
- PostgreSQL, cloud sync, Driver, elevation or system installation.
