# Next task

## Objective

Continue Community Phase A with pure, disabled authorization-code and PKCE
domain primitives. Do not add a browser, callback listener, API host, provider
call, database, secret storage, or account UI.

## First scope

- Add versioned single-use authorization-code metadata and PKCE challenge
  contracts to `KeyDeckStudio.Identity`.
- Add interfaces for atomic consume and token-family revocation, with only an
  in-memory fake inside tests.
- Validate expiry, exact redirect URI, state/nonce presence, S256-only PKCE,
  single-use transitions, reuse detection, and bounded input.
- Keep `AccountsEnabled` false and preserve the App/Agent dependency graph.

## Acceptance criteria

- No executable Community API project or listening endpoint exists.
- No real token, Google configuration, credential write, migration, remote call,
  UI, Driver, elevation, system installation, or external write is introduced.
- Release Build succeeds and all 218+ tests pass.

## Explicitly out of scope

- Actual Google or email/password sign-in.
- Production token creation, signing, hashing or persistence.
- PostgreSQL/ASP.NET Core Identity integration.
- Account UI, uploads, social/media features, Camera Kit, or cloud sync.
