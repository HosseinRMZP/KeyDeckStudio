# Next task

## Objective

Close the disabled Community Phase C Soundboard contract slice with a focused
cross-contract safety and integration audit; do not add a new product feature.

## First scope

- Verify draft save, server-owned eligibility, owner detail, archive/restore and
  owner index invariants together.
- Prove all future feature flags remain disabled and App/Agent have no Identity
  reference or Phase C runtime path.
- Add only missing focused invariant tests and correct documentation drift.
- Run full Restore, Release Build and all tests.

## Acceptance criteria

- Archived drafts cannot edit/detail-project but remain in the owner index.
- Stale asset revisions never project available; archive never mutates assets.
- No playback, route, database, network, storage, Driver or UI is introduced.
- `PROGRESS.md` records Phase C slice closure and exact verification results.

## Explicitly out of scope

- Phase D, playback/delivery, publication, discovery and social behavior.
- PostgreSQL, cloud sync, Driver, elevation or system installation.
