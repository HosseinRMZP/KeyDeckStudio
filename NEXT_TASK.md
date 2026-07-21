# Next task

## Objective

Add disabled owner-authored metadata editing for a private processed-media draft,
without moderation submission, publication, persistence or UI.

## First scope

- Define a separate bounded editable metadata record for title, description,
  category, normalized tags and explicit source/license declaration.
- Require authenticated exact owner, Private/Pending draft state and optimistic
  draft revision; snapshot mutable tag input.
- Keep server processing facts, output references, owner, counters, visibility
  and moderation state outside the edit command.
- Add deterministic exact replay/conflict and focused tests.

## Acceptance criteria

- Anonymous/non-owner, stale revision, malformed text/tags, missing source or
  license declaration and conflicting replay fail closed.
- Editing cannot change technical facts, outputs, owner, visibility, moderation
  or social counters.
- No moderation service, route, database, network operation, object-store call,
  public URL or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Moderation execution/submission, public discovery, publication and downloads.
- PostgreSQL, deployment, Camera Kit, cloud sync, Driver, elevation or system
  installation.
