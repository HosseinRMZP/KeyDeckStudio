# ADR 0087: Production-disabled complete browser-plan coordinator

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-24

## Context

The reviewed plan already has a closed sequential/parallel policy. Whole-plan
execution must preserve reviewed order and caller-owned idempotency identities,
while never silently continuing sequential work or leaving cancellable
parallel work running after a failure.

## Decision

Add an unregistered Application coordinator whose public construction reads
the false `MultiMonitorAutomation` default. A request must provide exactly one
unique launch and placement operation ID for every exact reviewed step.

Sequential policy awaits steps in reviewed order and starts no later step after
the first closed failure. Parallel policy starts the bounded plan (maximum four
steps), signals linked cancellation on the first closed failure, observes every
task and returns results in reviewed order. External cancellation has its own
closed plan result.

Tests use only fake step executors.

## Consequences

- Complete plans preserve exact per-step idempotency and result ordering.
- Parallel failure cancellation is best-effort for work already inside a
  non-cancellable platform call; later adapters still fail closed at each seam.
- Runtime composition, persistence and feature enablement remain absent.
