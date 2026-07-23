# ADR 0090: Strict non-secret Community API configuration

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

The health-only Community API needs a bounded way to receive future deployment
intent without accepting secret values or allowing configuration to claim that
runtime dependencies are healthy.

## Decision

Load only a versioned allowlist under `KeyDeckStudio:Identity`. Capability
booleans, an optional public HTTPS origin and opaque protected-reference IDs are
accepted with exact validation. Unknown keys, malformed scalars, partial
references and invalid origins return the complete disabled configuration.

Repository readiness and migration currency are runtime-owned evidence and are
not configurable. The loader fixes both to false. It resolves no reference,
reads no secret and exposes no validation detail through HTTP.

## Consequences

Deployment intent can be introduced incrementally without making the disabled
host ready or mapping Identity routes. A future production composition root
must replace the runtime-owned false values only with direct health/schema
evidence and must preserve fail-closed startup.
