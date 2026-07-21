# Next task

## Objective

Add a disabled server-owned moderation-intake receipt for an owner-completed
private processed-media draft, without moderation execution or publication.

## First scope

- Bind the receipt to the exact asset, owner, processed-output references,
  editable-metadata snapshot and draft revision.
- Require a `Private`/`Pending` draft with valid source/license metadata and an
  authenticated exact-owner submission request.
- Make server receipt creation deterministic, immutable and exact-replay safe.
- Keep queue placement, moderation decisions and public visibility out of scope.

## Acceptance criteria

- Missing metadata, anonymous/non-owner, stale revision, changed snapshot and
  conflicting replay fail closed.
- A receipt cannot change processing facts, outputs, owner, visibility,
  moderation state or counters.
- No moderator, queue, route, database, network, storage, public URL or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Moderation execution/decision, publication, discovery and downloads.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
