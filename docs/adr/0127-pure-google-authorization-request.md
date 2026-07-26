# ADR 0127: Pure canonical Google authorization request

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The protected Google registration payload proved only credential shape. A
future browser flow also needs one exact authorization request and must not let
callers substitute endpoints, scopes, redirect targets, PKCE methods or weak
correlation values.

## Decision

Add a pure unregistered builder fixed to Google's documented OpenID
authorization endpoint, authorization-code response, scopes `openid email
profile`, and `PKCE S256`. The callback is derived from the validated
non-loopback public HTTPS origin and one fixed path.

State and nonce are distinct canonical 256-bit unpadded base64url values. The
client ID uses the same bounded Google shape as protected registration, and the
PKCE challenge uses the existing exact 43-character contract. The result and
attempt redact every correlation value and the complete URI.

## Consequences

The future system-browser redirect can be produced deterministically without a
network request. State storage/consumption, Google callback parsing, token
exchange, ID-token verification and all routes remain absent and disabled.
