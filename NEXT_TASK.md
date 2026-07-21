# Next task

## Objective

Add a bounded, resumable account-deletion workflow contract foundation without
adding account UI, persistence, jobs or enabling Accounts.

## First scope

- Define versioned deletion request/state records with owner identity, workflow
  revision, UTC timestamps and coarse resumable steps.
- Define owner-authenticated request/cancel/progress transitions with exact
  revisions and deterministic terminal states.
- Require immediate session-revocation intent before destructive cleanup and
  keep retention/legal-hold decisions explicit rather than silently deleting.
- Add pure validation and focused transition tests only.

## Acceptance criteria

- Anonymous/non-owner transitions fail closed and cannot reveal account state.
- Replay, stale revisions, cancellation boundaries and terminal transitions are
  deterministic and tested.
- No actual data deletion, filesystem mutation, job runner, database, route,
  provider call, credential, network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Production retention policy, legal advice, account recovery and admin tools.
- Google calls, PostgreSQL/Identity, deployment, uploads, social/media features,
  Camera Kit, cloud sync, Driver, elevation or system installation.
