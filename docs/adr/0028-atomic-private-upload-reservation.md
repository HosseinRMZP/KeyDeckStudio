# ADR 0028: Atomic private-upload reservation

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-21

## Context

Checking owner upload quota separately from reservation creation permits races,
duplicate consumption and leaked quota after cancellation or partial failure.

## Decision

Atomically bind an admitted private-upload intent to an opaque short-lived
reservation and update per-owner active-count and declared-byte snapshots in the
same commit. The request ID is the replay key: exact replay returns prior state
and conflicting replay fails. Owner cancellation and server expiry atomically
move the reservation terminal and release quota.

## Consequences

Future persistence must enforce request/reservation uniqueness and quota changes
transactionally. Reservations contain no path, URL, object key or transfer
credential. This phase supplies contracts plus a thread-safe test repository;
no storage, signed session, worker, route or database is implemented.
