# ADR 0114: Bounded PostgreSQL serializable retry

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

Real PostgreSQL acceptance proved that concurrent create-or-link transactions
can correctly abort one participant with SQLSTATE `40001`. Returning the
provider exception would turn a recoverable concurrency race into a generic
failure, while broad or unbounded retries could duplicate ambiguous work.

## Decision

Wrap the complete create-or-link transaction in at most three attempts. Retry
only PostgreSQL serialization failures (`40001`) and deadlock aborts (`40P01`),
because PostgreSQL has definitively aborted those transactions. Each attempt
creates a fresh context and transaction. Delays are bounded to 10 and 20
milliseconds and honor caller cancellation.

Do not retry unique violations, connection failures, timeouts, cancellation or
unknown exceptions. The command is validated before the first context is
created, and the retry helper remains internal and unregistered.

## Consequences

A concurrent issuer/subject race can converge to the existing deterministic
`LinkedToDifferentAccount` decision after the winning transaction commits.
Retry exhaustion still fails closed with the original provider exception. The
other persistence workflows remain unchanged until each operation's replay and
commit-ambiguity semantics receive separate review.
