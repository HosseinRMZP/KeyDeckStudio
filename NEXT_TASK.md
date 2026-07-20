# Next task

## Objective

Continue Community Phase A with pure account-linking and session-lifecycle
policies. Keep the entire feature disabled and offline.

## First scope

- Add versioned account-link requests that use provider issuer/subject and never
  merge accounts by email alone.
- Require recent authentication for link/unlink operations and prevent removal
  of the final usable identity.
- Add pure logout, logout-all, refresh rotation and family-revocation state
  transitions with test-only in-memory adapters.
- Keep `AccountsEnabled` false and preserve the App/Agent dependency graph.

## Acceptance criteria

- Policy decisions are deterministic, bounded and covered for conflict,
  reauthentication, final-identity, rotation and reuse cases.
- No API host, browser, callback listener, provider call, credential, database,
  migration, network operation or account UI exists.
- Release Build succeeds and all 231+ tests pass.

## Explicitly out of scope

- Actual Google or email/password sign-in.
- Production token creation, cryptographic signing/hashing or persistence.
- PostgreSQL/ASP.NET Core Identity integration.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
