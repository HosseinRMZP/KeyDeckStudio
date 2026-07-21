# Next task

## Objective

Add a disabled exact-owner Soundboard detail projection with current SoundClip
availability revalidation and no playback or delivery authority.

## First scope

- Bind read authorization to the exact private Soundboard owner and revision.
- Revalidate every item against current server-owned asset ID, owner, type,
  revision, visibility and moderation state.
- Project ordered item IDs and an allowlisted available/unavailable result;
  exclude processed outputs and internal evidence.
- Fail closed on anonymous/non-owner or stale authorization and snapshot mutable
  inputs.

## Acceptance criteria

- An asset changed after collection save cannot be projected as available.
- The result contains no bytes, paths, URLs, credentials or playback authority.
- No route, database, network, storage or UI implementation is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Playback, signed URLs, sharing, publication, discovery and social counters.
- PostgreSQL, cloud sync, Driver, elevation or system installation.
