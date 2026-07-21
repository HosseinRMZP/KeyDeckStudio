# Next task

## Objective

Add a disabled atomic upload-reservation contract that bounds replay and owner
quota before any future signed quarantine session is created.

## First scope

- Bind a validated private-upload intent to an opaque reservation ID, owner and
  short UTC expiry without storing a path, URL or object key.
- Define deterministic per-owner active-count and declared-byte quota snapshots.
- Add one atomic test repository proving exact replay, concurrent quota
  enforcement, cancellation, expiry and rollback.
- Keep every future feature flag disabled and return generic public failures.

## Acceptance criteria

- Two concurrent reservations cannot both exceed count or byte quota.
- Failed, cancelled or expired work cannot leak quota; exact replay is
  idempotent and conflicting replay fails closed.
- No file read/write, signed URL, object store, scanner, worker, route, database,
  network operation or upload UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual transfer, quarantine completion, scanning, transcoding or publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
