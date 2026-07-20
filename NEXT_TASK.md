# Next task

## Objective

Complete the additive Creator Profile contract foundation for Community Phase A
without changing the existing positional profile contract.

## First scope

- Add versioned avatar/banner asset references and denormalized follower,
  following and upload projections as separate additive records.
- Define bounded create/update commands with optimistic concurrency and exact
  normalized-username uniqueness behind one atomic repository boundary.
- Keep counters explicitly non-authoritative and reject client-authored counter
  updates.
- Preserve the existing `CreatorProfile` public constructor and all disabled
  feature defaults.

## Acceptance criteria

- Validation, username conflict, concurrency and rollback are deterministic.
- Cancellation before mutation leaves profile state unchanged.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Media bytes, upload handling, social graph behavior and production storage.
- Google calls, token issuance, PostgreSQL/Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
