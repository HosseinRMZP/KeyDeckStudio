# ADR 0107: Unregistered authorization-code consumer

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

The existing authorization-code contract requires hashed lookup, exact
redirect and PKCE checks, expiry enforcement and exactly-once consumption.

## Decision

Add an unregistered EF implementation of `IAuthorizationCodeConsumer` using a
serializable transaction. It validates the hashed redemption before context
creation, performs an exact code-hash lookup, revalidates the persisted row and
delegates every decision to `AuthorizationStateTransitions`.

Only `Consumed` updates the consume timestamp and increments the optimistic
revision with overflow protection. Missing, mismatched, expired and previously
consumed attempts perform no write. Concurrency failures roll back and cannot
be translated into a second success.

## Consequences

Authorization-code metadata can be consumed atomically without handling a
plaintext code or verifier. Issuance, HTTP routes, production registration and
deployment-database access remain absent.
