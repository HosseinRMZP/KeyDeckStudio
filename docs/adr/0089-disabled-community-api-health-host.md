# ADR 0089: Disabled Community API health host

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

The Identity contracts have no executable composition root. Introducing account
or token endpoints before production persistence, protected signing material,
schema readiness and provider validation would bypass the existing startup gate.

## Decision

Add a separate `KeyDeckStudio.Community.Api` ASP.NET Core executable. Its
composition root always evaluates `IdentityCapabilityConfiguration.Disabled`.
It exposes only cache-disabled, detail-free liveness and readiness endpoints.
Liveness reports process availability; readiness returns unavailable while the
Identity startup gate is blocked. No account, authorization, callback, token,
database, migration, provider or secret-resolution route is mapped.

The Desktop App and Agent do not reference, start or register this executable.

## Consequences

The disabled server boundary can be exercised with real loopback HTTP without
creating credentials or enabling Community behavior. Later Phase 2D slices must
add each dependency behind the startup gate and must not turn readiness green
until every prerequisite is explicitly satisfied and security-tested.
