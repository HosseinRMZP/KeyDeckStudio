# ADR 0103: Unregistered Identity create-or-link adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

The reviewed relational model and hardened unopened Npgsql data source still
have no repository behavior. Implementing the complete Identity repository at
once would widen the trust boundary before one transaction can be audited.

## Decision

Add one deliberately narrow, unregistered EF adapter for the existing
`CreateOrLinkIdentityCommand` and `CreateOrLinkIdentityResult` contracts. It
validates the complete command before creating a context, opens a serializable
transaction, reads only the exact account and issuer/subject link, applies the
existing pure linking policy, enforces the 16-link and unique-ID bounds, and
commits the account and link together.

Persisted rows are validated again when mapped to domain contracts.
Server-owned security and optimistic revision values begin at zero. Constraint
or serialization failures are not translated into success; the transaction
rolls back and a future bounded orchestration layer owns any retry policy.

The adapter intentionally does not implement the complete
`IIdentityWorkflowRepository` contract. It is exercised through the same EF
relational model with an in-memory SQLite database, remains compatible with the
pinned Npgsql provider, and is not registered by the API, App or Agent.

## Consequences

Create-or-link now has audited atomic persistence behavior without enabling an
account route or contacting a deployment database. The remaining repository
operations, PostgreSQL concurrency acceptance, composition, migrations,
readiness and endpoint mapping remain separate future decisions.
