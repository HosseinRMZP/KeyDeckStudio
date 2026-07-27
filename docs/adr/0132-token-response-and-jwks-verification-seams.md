# ADR 0132: Token response and JWKS verification seams

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The callback coordinator ended at a token-free exchange port. Provider
responses contain bearer, refresh and ID tokens and therefore cannot be exposed
to application code, logs or the resulting verified identity. The future
network and JWKS implementations also need narrow contracts that fail closed.

## Decision

Add an unregistered token-endpoint transport returning one owned bounded
response body only on success, plus a JWKS ID-token verifier receiving a
borrowed compact token, configured client ID, stored nonce hash and UTC
observation time. The verifier contract requires signature, algorithm/key ID,
issuer, audience/authorized presenter, time, nonce and subject verification.

Add an internal coordinator implementing the existing token-free exchange port.
It accepts only a successful JSON token response containing unique
`access_token`, positive `expires_in`, exact `Bearer` token type and compact
`id_token`; unknown provider fields are ignored. It extracts only the ID token,
zeroes the temporary response copy, disposes response/token buffers, and returns
only a canonical issuer/subject or a closed rejected/unavailable status.

## Consequences

Fake transport and fake JWKS-verifier tests cover ordering, malformed input,
closed failures, cancellation, redaction and disposal without network access.
No HTTP client, key download, route, registration or credential was added. A
future transport must fix HTTPS endpoints and enforce explicit timeout,
cancellation and redirect policy before registration.
