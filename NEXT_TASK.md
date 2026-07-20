# Next task

## Objective

Add pure Creator Profile read-authorization and public-projection policies for
Community Phase A without exposing a route or enabling Community.

## First scope

- Define owner, authenticated non-owner and anonymous read contexts.
- Fail closed for private profiles and suspended/deleted accounts; public reads
  must also require the future Accounts and Community gates.
- Produce a bounded public projection that excludes ownership/internal revision
  state and exposes only approved profile fields and opaque media references.
- Keep optional country and social links subject to explicit profile visibility
  policy; do not implement following, blocking or discovery.

## Acceptance criteria

- Read decisions and public projections are deterministic and fail closed.
- Private/internal fields never enter anonymous public output.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Media bytes, upload handling, social graph behavior and production storage.
- Google calls, token issuance, PostgreSQL/Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
