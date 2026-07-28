# ADR 0174: Unified email and external sign-in completion

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The owned account adapters and provider-neutral completion boundary existed
separately. Both accepted authentication paths need one consistent orchestration
surface without duplicating session or token behavior.

## Decision

Add one internal coordinator with separate email and external-identity methods.
Each method obtains the corresponding owned account lease and delegates it to
the same completion coordinator. Missing leases return the same generic failed
result. Caller cancellation propagates before dependency work.

## Consequences

Eleven fake-only cases cover accepted and rejected email/external outcomes,
fresh email reads, common request forwarding, dependency failure parity and
cancellation. No route, runtime registration, response serialization or UI is
added.
