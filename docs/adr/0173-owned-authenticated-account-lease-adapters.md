# ADR 0173: Owned authenticated-account lease adapters

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

Email sign-in returns only an accepted account ID, while atomic external
identity create/link returns an account snapshot and link. Both need the same
owned account input required by sign-in completion.

## Decision

Add internal adapters that map both accepted outcomes to one disposable account
lease. Email acceptance must contain an exact generic public success and is
followed by a fresh account read. External identity acceptance must contain a
valid successful decision, exact account and matching link. Both require the
same active account and authentication timeline.

All malformed, stale, foreign, inactive, rejected or unavailable inputs return
no lease. Caller cancellation propagates. Lease disposal releases the account
snapshot and diagnostics redact identity.

## Consequences

Fifteen fake-only cases cover both accepted paths, every account state,
rejection, stale/foreign data, reader failure, cancellation and disposal. No
route, runtime registration, response serialization or UI is added.
