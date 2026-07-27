# ADR 0147: Owned unregistered Google authorization host

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Authorization preparation and callback host handling were separately owned.
The disabled foundation needed one lifetime boundary proving the entire
prepare-to-provider-to-callback-to-browser path and deterministic disposal.

## Decision

Add one internal unregistered host composition that owns the existing callback
flow and fake host coordinator. It exposes only preparation and callback
handling and rejects both after disposal. Construction delegates to the already
reviewed owned flow and cleans partial construction.

## Consequences

Generated-key, fake-token-endpoint, fake-JWKS, protected-registration, and fake
response-sink tests prove the complete browser path and post-disposal rejection.
No ASP.NET route, real response, runtime registration, real request, migration,
or App/Agent reference is added.
