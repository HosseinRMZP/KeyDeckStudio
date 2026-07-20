# Next task

## Objective

Add pure replay, idempotency and abuse-throttling policy contracts before any
Identity transport adapter is allowed to exist.

## First scope

- Define bounded per-operation rate-limit policy and generic retry metadata.
- Define request-id idempotency/replay states with atomic consume contracts and
  a thread-safe test-only implementation.
- Ensure authorization start, callback, redemption and refresh have stricter
  independent budgets than logout operations.
- Keep client/network addresses hashed or classified; never retain raw IPs in
  contracts or diagnostics.

## Acceptance criteria

- Boundary, retry, concurrency, replay and expiry behavior is deterministic.
- Public throttling results do not expose account existence or internal keys.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all 273+ tests pass.

## Explicitly out of scope

- Distributed rate limiting, Redis, HTTP middleware and production storage.
- Google calls, token issuance, PostgreSQL/Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
