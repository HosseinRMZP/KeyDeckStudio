# ADR 0157: Atomic account and email registration

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Email registration needs an account and its unverified credential to appear
together. Writing them through separate repositories would allow address races
to leave an orphan account or a credential whose owner does not exist.

## Decision

Add one internal atomic writer command containing the exact proposed account
and email credential. Their owner IDs and creation timeline must match. An
unregistered coordinator first applies the existing registration prerequisites,
owns and disposes the candidate password, obtains only an opaque password
reference from `IEmailPasswordHasher`, and submits the pair once. Exact replay
is idempotent; a competing canonical address produces the same accepted public
result without an account ID. Unavailable dependencies fail closed.

## Consequences

A lock-protected fake writer proves one account and one credential are committed
together under concurrency, injected failure leaves neither object, and every
password path disposes the candidate. Creating and cleaning a production
password-reference reservation remains a future adapter concern. No password
algorithm, production persistence, migration, delivery, session, route,
runtime registration, or UI is added.
