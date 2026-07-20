# ADR 0020: Identity request completion lifecycle

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Admission cannot safely claim success before a future domain transaction commits,
and retryable failures must not leave replay state permanently in progress.

## Decision

Accepted requests receive a bounded lease. A reported successful commit or
terminal failure completes replay; a retryable failure releases replay but does
not refund rate-limit consumption. Duplicate equal outcomes are idempotent and
conflicting outcomes fail closed. Completion and replay mutation are atomic.

## Consequences

The future operation handler must report its outcome only after its own atomic
domain work resolves. Phase A provides contracts, pure transitions and a
test-local implementation only; no endpoint or account operation exists.
