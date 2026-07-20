# Next task

## Objective

Continue Community Phase A with a transactional Identity repository boundary
and deterministic test-only implementation. Keep it disabled and offline.

## First scope

- Define bounded repository interfaces for accounts, exact issuer/subject links,
  authorization-code consumption, sessions and refresh-token families.
- Define one explicit transaction/use-case boundary for create-or-link,
  unlink, rotate, logout and logout-all operations.
- Add a thread-safe in-memory implementation inside tests to prove uniqueness,
  atomicity, cancellation and rollback behavior under concurrency.
- Keep `AccountsEnabled` false and preserve the App/Agent dependency graph.

## Acceptance criteria

- Concurrent create/link and refresh operations have deterministic single
  winners; failed operations do not leave partial state.
- Stored diagnostics expose no credential or secret-derived value.
- No executable API, provider call, real token, credential store, database,
  migration, network operation or account UI exists.
- Release Build succeeds and all 245+ tests pass.

## Explicitly out of scope

- PostgreSQL, EF Core, ASP.NET Core Identity and actual Google/email sign-in.
- Production token generation, cryptographic signing/hashing or deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
