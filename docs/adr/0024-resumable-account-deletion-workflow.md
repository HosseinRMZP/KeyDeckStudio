# ADR 0024: Resumable account-deletion workflow

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Account deletion crosses sessions, identity, profile, content, retention and
legal obligations. A single destructive request cannot safely represent partial
progress, replay, cancellation or holds.

## Decision

Represent deletion as a versioned, optimistic state machine. A recently
authenticated owner starts or cancels it. Every request first requires a
server-owned session-revocation receipt. Cleanup requires a separate explicit
retention decision; a legal hold moves the workflow to a blocked stage. Exact
workflow IDs and revisions make replay and stale progress deterministic.

## Consequences

Future persistence must commit state and required account status atomically and
resume each stage idempotently. Cancellation stops at the cleanup boundary.
This phase adds contracts, validation and pure tests only; it performs no data
deletion, session mutation, retention action, background job or network call.
