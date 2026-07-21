# Next task

## Objective

Perform a bounded Community Phase A cross-workflow capability audit and add the
minimum pure policy needed to keep all Identity operations fail-closed while
Accounts and Community remain disabled.

## First scope

- Inventory existing authentication, session, Creator Profile, disclosure,
  deletion and export operations against account status and feature gates.
- Add one versioned capability policy only where cross-workflow enforcement is
  currently missing; reuse generic public outcomes and avoid duplicate models.
- Prove suspended, deletion-pending and deleted accounts cannot start unrelated
  workflows, and disabled defaults authorize nothing.
- Add focused invariant tests and update Phase A documentation.

## Acceptance criteria

- No operation becomes enabled and all future feature defaults remain false.
- Internal denial reasons cannot become an account-existence oracle.
- No route, handler, provider call, persistence, database, network operation,
  account UI or production service is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Phase B media/upload implementation and any Community UI.
- Google calls, PostgreSQL/Identity, deployment, social features, Camera Kit,
  cloud sync, Driver, elevation or system installation.
