# ADR 0105: Unregistered Identity unlink adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

Create-or-link and bounded reads are implemented as unregistered adapters.
Unlink must preserve recent authentication, exact ownership and the final
usable identity in one atomic operation.

## Decision

Add a narrow unregistered EF unlink adapter using a serializable transaction.
It validates the request before context creation, reads the exact account and
at most 17 owned links, rejects persisted state beyond the 16-link policy
bound, revalidates every row, and delegates the decision to the existing pure
unlink policy. Only an `Allowed` decision removes the exact tracked link and
commits.

Missing accounts, stale authentication, non-owned links and final-link removal
return their existing closed decisions without a write. Serialization or
constraint failure rolls the transaction back; retry remains a future
orchestration responsibility.

## Consequences

The unlink workflow has relational atomicity without implementing the complete
repository, enabling an endpoint or contacting a deployment database.
