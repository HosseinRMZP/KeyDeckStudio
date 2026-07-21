# Next task

## Objective

Add a disabled owner-safe moderation-result projection for an exact private
media decision, without exposing reviewer identity or enabling publication.

## First scope

- Authorize only the authenticated exact owner of the decided intake asset.
- Project only asset ID, Approved/Rejected outcome, a safe actionable reason,
  decision time and a bounded next-action classification.
- Bind projection authorization to the exact decision and draft revision.
- Exclude reviewer identity, authorization revision and internal intake details.

## Acceptance criteria

- Anonymous/non-owner, missing decision and stale/mismatched binding fail closed.
- Projection cannot contain reviewer IDs, request/intake IDs, outputs, metadata,
  internal authorization facts, URLs, paths or delivery credentials.
- Approved projection does not change visibility or publish the asset.
- No UI, route, database, network, storage or notification implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Appeals, publication, discovery, reports, strikes and downloads.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
