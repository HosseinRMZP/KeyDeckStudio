# ADR 0203: Four-reference Google runtime readiness admission

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Builds on: ADRs 0101, 0116-0118 and 0191
- Depends on: ADR 0199

## Context

The PostgreSQL migration is already an offline artifact and the schema probe is
strictly read-only. Earlier short-lived readiness evidence binds only provider
registration and signing references, while authenticated Google startup owns
four distinct references. Configuration admission must not be confused with
proof that the exact schema and all four protected values were available.

## Decision

Add one internal pure readiness-admission policy over an already-admitted
Google activation plan and one non-secret evidence snapshot.

Evidence is accepted only when repository and exact-migration claims are both
positive; its version is current; all timestamps are UTC; it is already
observed, not expired and has a lifetime no longer than five minutes; and its
provider-registration, PostgreSQL connection, ES256 signing and refresh-HMAC
references exactly match the four plan references.

Every invalid, missing, stale or mismatched input returns the same singleton
blocked result. Evidence and result diagnostics redact all references and
timestamps. The policy does not resolve a reference, inspect a secret, query a
database or manufacture readiness evidence.

## Consequences

Twelve fake-reference cases cover exact admission, repository/migration
failure, every reference mismatch, missing and unavailable evidence, time and
version bounds, disabled plans and redacted diagnostics.

Offline migration execution remains separate from runtime. A later bounded
source must prove the exact schema and four references, and the target
deployment must select its migration runner and DDL role. Production continues
to use unavailable readiness and this admission has no consumer.

No migration execution, database connection, protected-value resolution,
runtime registration, route, listener, response serialization, production
credential, real network traffic, Driver or UI is added.
