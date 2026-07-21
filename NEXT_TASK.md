# Next task

## Objective

Add a disabled bounded exact-owner Soundboard index projection so archived
drafts can be discovered for restore without exposing item or media details.

## First scope

- Accept one to 100 validated private Soundboard drafts for one exact owner.
- Require authenticated exact owner and snapshot the mutable input collection.
- Project collection ID, normalized name, Active/Archived status and update time
  in deterministic newest-first order.
- Reject mixed owners, duplicate IDs and oversized or invalid input.

## Acceptance criteria

- Anonymous/non-owner and mixed-owner input fail closed.
- Projection contains no item IDs, asset revisions, media evidence or playback
  authority.
- No route, pagination backend, database, network, storage or UI implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Permanent deletion, playback, sharing, publication and social behavior.
- PostgreSQL, cloud sync, Driver, elevation or system installation.
