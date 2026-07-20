# Next task

## Objective

Add transport-neutral Community Identity API contracts without creating an
ASP.NET host, route listener or network behavior.

## First scope

- Define versioned bounded request/result contracts for authorization start,
  provider callback completion, code redemption, refresh, logout and logout-all.
- Keep executable paths, provider tokens, plaintext authorization codes,
  refresh tokens and secrets out of diagnostic representations.
- Add a pure endpoint-policy validator for protocol version, request IDs,
  redirect binding, cancellation/timeout metadata and generic public errors.
- Keep the contracts unreferenced by the App and Agent and Accounts disabled.

## Acceptance criteria

- Malformed, oversized, stale and unsupported requests fail closed.
- Public failures do not disclose account existence, provider details or
  credential-derived values.
- No ASP.NET host, socket, provider call, credential, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all 263+ tests pass.

## Explicitly out of scope

- Actual endpoints, HTTP hosting, Google calls, token issuance and storage.
- PostgreSQL/EF Core/ASP.NET Core Identity and deployment.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
