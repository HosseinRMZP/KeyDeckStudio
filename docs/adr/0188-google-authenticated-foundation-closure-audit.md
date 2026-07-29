# ADR 0188: Google authenticated foundation closure audit

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The final internal builder now owns bounded authorization preparation,
single-use callback correlation, provider verification, account linking and
authenticated token creation. Before declaring this disabled foundation
stable, one builder-created path needed to join preparation and a provider
denial through the same final composition, and production isolation needed to
be re-audited.

## Decision

Keep the complete foundation internal and unregistered. Add one generated-key,
fake-HTTP regression that prepares a real attempt, extracts its generated state
from the authorization URI, completes `access_denied`, and replays the same
borrowed correlation through the same composition.

Both completions must be the same generic token-free failure. Correlation
resolution is single-use. Neither fixed-endpoint handler may receive a request,
and the provider-denied branch stops before repository access. The preparation
result remains the exact owner of the browser correlation reference.

The isolation audit requires the builder and final composition to have no
production consumers, the App and Agent to have no Community API project
reference or Google UI, and `Program.cs` to retain only liveness, readiness and
disabled-capabilities routes. No Google service registration or authenticated
response serialization is permitted.

## Consequences

The builder suite now passes ten generated-key and fake-HTTP cases. The complete
normal Integration suite passes 859 tests with three explicit external cases
skipped. The isolation searches found no route, runtime registration, response
serialization or UI exposure.

This is the stable production-disabled preparation-to-authenticated-callback
boundary. Any route, registration or user-visible sign-in work requires a new
explicitly reviewed runtime-activation decision.
