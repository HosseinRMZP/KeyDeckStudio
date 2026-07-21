# Next task

## Objective

Add a disabled owner-safe appeal-result projection for an exact private-media
appeal resolution, without reviewer disclosure, notification or publication.

## First scope

- Authorize only the authenticated exact asset owner and require a resolution.
- Project asset ID, draft revision, Upheld/Overturned/NeedsMoreInformation,
  owner-safe reason, resolution time and a closed next action.
- Bind read authorization to the complete exact resolution snapshot.
- Exclude reviewer, appeal/request/decision IDs and owner statement.

## Acceptance criteria

- Anonymous/non-owner, missing resolution and stale/mismatched read binding fail
  closed.
- Projection contains no reviewer/authorization data, internal IDs, statement,
  outputs, metadata, URLs, paths or credentials.
- Overturned projection does not mutate the decision or publish the asset.
- No UI, notification, route, database, network or storage implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Publication, reports, copyright claims, strikes, discovery and downloads.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
