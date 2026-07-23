# ADR 0092: Bounded null Community readiness source

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

The runtime-evidence composer needs an asynchronous source boundary before any
repository, schema or protected-reference adapter can be reviewed. An
unbounded or background probe could delay startup, leak work or accidentally
introduce external I/O.

## Decision

Define one cancellation-aware readiness-source read and wrap it with a hard
positive timeout capped at five seconds. Internal timeout cancels the source and
returns immutable unavailable evidence; caller cancellation propagates.

Production registers a stateless null source and reads it once during startup
with a one-second bound. It performs no I/O, polling, reference resolution or
background work.

## Consequences

The host remains immediately and deterministically unavailable for Identity.
Future probes must implement the same bounded contract and will require a
separate security review before replacing the null source.
