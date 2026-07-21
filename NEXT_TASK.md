# Next task

## Objective

Add a disabled bounded owner appeal request for an exact Rejected private-media
decision, without appeal processing, notification or publication.

## First scope

- Require the authenticated exact owner and bind to the exact rejected decision,
  asset and draft revision.
- Accept one trimmed NFC plain-text appeal statement with a strict length limit.
- Create an immutable Pending appeal receipt with deterministic exact replay.
- Keep reviewer identity, internal notes and decision mutation outside owner input.

## Acceptance criteria

- Anonymous/non-owner, Approved decisions, stale binding, malformed text and
  conflicting replay fail closed.
- Appeal creation cannot reverse the decision, alter moderation/visibility or
  expose reviewer, intake, output, URL, path or credential data.
- No appeal review, moderator UI, notification, route, database, network or
  storage implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Appeal resolution, publication, discovery, reports, strikes and downloads.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
