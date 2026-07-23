# ADR 0086: Bounded expiring window-token registry

- Status: Accepted; supersedes the one-entry registry detail in ADRs 0078 and 0080
- Date: 2026-07-24

## Context

One selected-window slot is safe for sequential placement but makes the reviewed
parallel policy impossible: a second discovery replaces the first token before
placement. Failed orchestration after discovery can also leave an unused token.

## Decision

Replace the single slot with a synchronized registry containing at most four
opaque token/handle leases. Each lease:

- expires after 30 seconds;
- is independently consumed exactly once;
- rejects replay;
- never exposes its handle outside the Windows adapter;
- is pruned on access.

Registering a fifth live token evicts only the oldest. Ambiguous, missing or
cancelled discovery does not clear unrelated leases. The existing `Replace`
helper remains only for sequential adapter tests and clears before registering.

## Consequences

- At most four reviewed windows can safely wait for independent placement.
- Abandoned tokens cannot grow without bound and expire automatically.
- A future parallel plan runner may now share discovery/placement adapters;
  runtime registration and the feature gate remain unchanged.
