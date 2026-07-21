# Next task

## Objective

Add a bounded account-data export contract foundation without generating an
archive, reading user data, adding UI or enabling Accounts.

## First scope

- Define versioned owner-authenticated export request/state contracts with
  optimistic revisions, UTC expiry and coarse resumable stages.
- Define an allowlisted export manifest that explicitly excludes credentials,
  token hashes, secrets, abuse signals and other users' data.
- Make replay, cancellation, expiry and terminal transitions deterministic.
- Add pure validation and focused transition tests only.

## Acceptance criteria

- Anonymous/non-owner requests fail closed and reveal no account existence.
- Manifest categories and excluded categories are explicit and bounded.
- No archive/file creation, data query, signed URL, job runner, database, route,
  provider call, credential, network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual export collection, serialization, download and retention scheduling.
- Google calls, PostgreSQL/Identity, deployment, uploads, social/media features,
  Camera Kit, cloud sync, Driver, elevation or system installation.
