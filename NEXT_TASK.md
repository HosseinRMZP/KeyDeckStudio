# Next task

## Objective

Start disabled Community Phase C with a private owner-only Soundboard collection
draft, without playback, sharing, persistence or UI.

## First scope

- Define bounded trimmed NFC name/description and an ordered collection of 1-64
  opaque SoundClip asset references.
- Require the authenticated exact owner, Private visibility and optimistic
  collection revision.
- Reject empty/duplicate assets and invalid/non-contiguous ordering; snapshot
  mutable input collections.
- Add deterministic exact replay/conflict behavior and focused tests.

## Acceptance criteria

- Anonymous/non-owner, malformed text, duplicate/missing items, stale revision
  and conflicting replay fail closed.
- Collection records contain no media bytes, paths, URLs, credentials, playback
  actions, social counters or public delivery authority.
- No player, sharing, route, database, network, storage or UI implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Publication, discovery, downloads, likes, comments and follows.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
