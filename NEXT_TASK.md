# Next task

## Objective

Add a disabled trusted moderation-appeal resolution for an exact Pending private-
media appeal, without publication, notification or decision mutation.

## First scope

- Require an authorized human reviewer distinct from the original decision
  reviewer and bind to the exact appeal receipt and rejected decision.
- Use a closed Upheld/Overturned/NeedsMoreInformation outcome and bounded reason.
- Record one immutable server-owned resolution with deterministic exact replay.
- Keep the original decision and asset Private/Pending state immutable.

## Acceptance criteria

- Missing/non-Pending appeal, untrusted/automated/same reviewer, stale binding,
  unknown outcome and conflicting replay fail closed.
- Owner commands cannot author resolution, reviewer identity or resolution time.
- Overturned does not itself publish or create delivery authority.
- No moderator UI, notification, route, database, network or storage implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Owner-facing appeal-result projection, publication, reports, strikes/downloads.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
