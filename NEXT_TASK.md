# Next task

## Objective

Add a pure Identity request-pipeline coordinator that composes existing gates
and policies without introducing a transport adapter.

## First scope

- Define deterministic ordering for startup readiness, request validation,
  replay registration and rate-limit evaluation.
- Return only generic public results while preserving explicit internal stop
  reasons for test assertions and redacted diagnostics.
- Use test-only fakes to prove that rejected gates do not mutate replay or
  limiter state and accepted requests consume exactly once.
- Keep every future capability disabled and all side effects behind existing
  contracts.

## Acceptance criteria

- Pipeline ordering, cancellation and fail-closed behavior are deterministic.
- Rejected requests cannot partially consume downstream state.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Distributed rate limiting, Redis, HTTP middleware and production storage.
- Google calls, token issuance, PostgreSQL/Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
