# Next task

## Objective

Define the pure completion lifecycle for an admitted Identity request without
executing an account operation or introducing a transport adapter.

## First scope

- Define success, retryable failure and terminal failure transitions for a live
  admitted request.
- Complete replay state only after a successful or terminal domain outcome;
  never mark success before the future atomic domain commit.
- Define bounded lease/expiry and idempotent completion behavior with a
  thread-safe test-only implementation.
- Keep audit metadata structured, minimal and redacted; retain no request body,
  credential, fingerprint or raw client address.

## Acceptance criteria

- Completion, duplicate completion, failure and expiry are deterministic.
- Cancellation before transition leaves state unchanged.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Distributed coordination, HTTP middleware and production storage.
- Google calls, token issuance, PostgreSQL/Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
