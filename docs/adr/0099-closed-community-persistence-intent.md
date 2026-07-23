# ADR 0099: Closed Community persistence deployment intent

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

The provider-neutral Identity model must not lead directly to connection
strings, implicit provider selection or deployment-controlled runtime
readiness. A future PostgreSQL adapter needs a narrow reviewed configuration
boundary first.

## Decision

Accept one versioned `KeyDeckStudio:IdentityPersistence` section. The provider
is exactly `PostgreSql`; the connection is represented only by an opaque
`ProtectedConfigurationReference`. Command timeout is bounded to 1-30 seconds
and maximum pool size to 1-100, with conservative defaults of 5 and 20.

Unknown, secret-bearing, runtime-readiness, partial, malformed and
case-mismatched settings return the complete valid unconfigured state. The
intent is not loaded by the production composition root and cannot resolve a
reference, load a provider, open a connection or claim readiness.

## Consequences

Deployment shape can be reviewed without adding a database provider or secret.
Reference resolution, PostgreSQL packages, migrations, repository operations,
schema checks and runtime registration remain separate fail-closed milestones.
