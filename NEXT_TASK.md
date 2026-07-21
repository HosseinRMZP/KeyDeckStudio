# Next task

## Objective

Add a disabled exact-owner optimistic archive lifecycle for private Soundboard
drafts without deleting referenced media.

## First scope

- Define Active/Archived state with exact collection and owner binding.
- Require authenticated exact owner, optimistic revision, UTC time and an
  idempotency request ID for archive and restore.
- Make archived Soundboards ineligible for owner detail projection.
- Keep referenced SoundClip assets unchanged and snapshot retained state.

## Acceptance criteria

- Anonymous/non-owner, stale revision, target mismatch and conflicting replay
  fail closed without mutation.
- Archive/restore exact replay is deterministic; timestamps move forward.
- No asset deletion, playback, sharing, route, database, network, storage or UI.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Permanent deletion, retention jobs, publication and social behavior.
- PostgreSQL, cloud sync, Driver, elevation or system installation.
