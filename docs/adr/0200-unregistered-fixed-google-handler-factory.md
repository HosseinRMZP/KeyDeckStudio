# ADR 0200: Unregistered fixed Google handler factory

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Depends on: ADRs 0136, 0194, 0198 and 0199

## Context

The authenticated Google runtime startup seam requires two independently owned
HTTP handlers: one for the fixed token endpoint and one for the fixed JWKS
endpoint. ADR 0199 left their concrete construction policy blocked. Selecting
that policy must not register or activate the runtime, send real Google
requests, or introduce production credentials.

## Decision

Add one internal, unregistered
`CommunityGoogleFixedEndpointHandlerFactory`. Each call creates a fresh
`SocketsHttpHandler` through the corresponding fixed-endpoint transport and
then applies the same exact policy:

- no redirects, decompression, proxy, cookies, ambient credentials,
  pre-authentication or activity-header propagation;
- TLS 1.2 or TLS 1.3 only, online certificate-revocation checking and the
  platform certificate-validation callback;
- a five-second connection timeout, five-minute pooled lifetime, one-minute
  pooled idle timeout and two-second response-drain timeout;
- at most 16 connections per server, 16 KiB of response headers and 64 KiB of
  response-drain data; and
- no multiple HTTP/2 connections.

Pre-cancellation is observed before handler allocation. Token and JWKS handlers
are never shared. Their destinations remain constants owned by their existing
transports, rather than factory inputs.

Tests inspect the complete policy and ownership using no network, credentials
or custom certificate callback. Diagnostics expose only fixed redacted policy
labels.

## Consequences

The handler-construction row in the activation review is defined internally,
but runtime activation remains blocked. Target-deployment acceptance must still
prove direct outbound connectivity and online revocation reachability.

No dependency-injection registration, hosted service, route, listener change,
response serialization, production secret, real Google traffic, Driver or UI
is added.
