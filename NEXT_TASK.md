# Next task

## Objective

Add the server-owned disclosure-preference contract foundation used by Creator
Profile public projection without exposing settings UI or enabling Community.

## First scope

- Define a versioned preference record with owner ID, country/social disclosure,
  optimistic revision and UTC timestamps.
- Define owner-authenticated create/update commands and an atomic repository
  boundary with deterministic revision conflicts and rollback.
- Keep defaults private and ensure anonymous/public callers cannot mutate
  disclosure preferences.
- Compose stored preferences into the existing public-projection policy without
  adding general settings, telemetry or social behavior.

## Acceptance criteria

- Preference ownership, concurrency, cancellation and rollback are deterministic.
- Default or missing preferences disclose neither country nor social links.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- General account settings, telemetry, social graph behavior and production storage.
- Google calls, token issuance, PostgreSQL/Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
