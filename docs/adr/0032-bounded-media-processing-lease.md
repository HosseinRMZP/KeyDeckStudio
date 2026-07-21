# ADR 0032: Bounded media processing lease

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

Accepted metadata alone must not authorize unbounded processing, arbitrary
program execution or replay of stale worker results.

## Decision

Create only server-owned leases bound to the exact accepted metadata timestamp,
reservation revision and quarantine object. Profiles are closed versioned enum
values for sound clips and video memes; no executable, argument, codec or output
path is configurable. Each lease snapshots bounded execution time, memory,
derived-output bytes, attempt count and lifetime. Completion must precede expiry
and both completion and expiry require exact revision and deterministic replay.

## Consequences

Uninitialized values, rejected metadata, profile mismatch, stale revision, late
completion and conflicting replay fail closed. The contract describes limits but
does not enforce an operating-system sandbox. No worker, process, file, queue,
storage, route, database or network integration is implemented.
