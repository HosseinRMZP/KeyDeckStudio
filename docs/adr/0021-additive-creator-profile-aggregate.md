# ADR 0021: Additive Creator Profile aggregate

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Avatar/banner references, social counters and optimistic concurrency are needed
without breaking the existing public positional `CreatorProfile` contract or
mixing server projections into client-editable input.

## Decision

Keep `CreatorProfile` unchanged. Compose it with separate versioned asset
references, projected counters and a revision in `CreatorProfileAggregate`.
Reserve exact normalized usernames and update revisions through one atomic
repository boundary. Client write commands never contain projected counters.

## Consequences

Future persistence must enforce account ownership, username uniqueness and
revision comparison transactionally. Counters remain non-authoritative. Phase A
provides validation and a test-local repository only; no media or social
behavior is enabled.
