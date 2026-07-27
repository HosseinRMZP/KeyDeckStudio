# ADR 0155: Atomic email credential repository port

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The pure email credential transitions require canonical-address uniqueness,
exact-revision writes, and single-use proof consumption. Splitting their reads
and writes across separate repository calls would allow registration races,
stale updates, and proof replay.

## Decision

Define one narrow internal repository port whose registration, proof creation,
address verification, and password recovery operations are atomic. Proof
consumption identifies the exact proof, executes the existing exact-revision
transition inside the atomic boundary, and mutates state only on success. Only
one active unconsumed proof per credential and purpose is accepted. Repository
data contains only canonical addresses, opaque password references, and
canonical proof digests. A lock-protected in-memory adapter exists only in
tests and observes cancellation before mutation.

## Consequences

Concurrent tests prove one registration winner, generic address-collision
results, one active proof per purpose, one proof-consumption winner, rejection
without consuming the valid proof, stale-revision rollback, canonical lookup,
atomic password replacement, and pre-cancellation. No EF mapping, migration,
password algorithm, sender, route, runtime registration, or UI is added.
