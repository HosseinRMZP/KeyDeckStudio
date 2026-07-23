# ADR 0093: Exact disabled Community endpoint manifest

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

Negative tests for one account path do not prevent another route from being
added accidentally. The disabled executable needs an explicit startup
invariant for its complete HTTP surface.

## Decision

Materialize and validate the final endpoint collection before `Run`. Exactly
two static route endpoints are accepted: `GET /health/live` and
`GET /health/ready`. Missing, duplicate, dynamic, extra, multi-method or
mutating endpoints fail startup with one generic error.

## Consequences

No Identity or other application route can be added silently. Enabling a future
route requires an explicit manifest and ADR change together with its complete
security and behavior tests.
