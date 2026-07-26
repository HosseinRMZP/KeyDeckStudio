# ADR 0111: Unregistered composed Identity workflow repository

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-26

## Context

Every operation in `IIdentityWorkflowRepository` now has a separately reviewed
relational adapter, but no single implementation exposes the complete existing
port.

## Decision

Add one unregistered `CommunityIdentityWorkflowRepository` that constructs the
reviewed reader and transactional adapters over the same
`IDbContextFactory<CommunityIdentityDbContext>` and delegates every interface
method unchanged.

The composition adds no retry, caching, transaction nesting, route mapping,
secret resolution, readiness claim or new persistence behavior. Each operation
continues to own its existing bounded context and transaction.

## Consequences

Future service composition can depend on the existing complete repository port
without bypassing reviewed adapters. The repository remains absent from the API
service container and has not contacted PostgreSQL.
