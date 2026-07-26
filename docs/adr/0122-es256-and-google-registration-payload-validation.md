# ADR 0122: ES256 and Google registration payload validation

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

A non-empty protected value proves only that a reference resolved. It cannot
prove that the server can sign tokens or that a Google web-server registration
has the required bounded fields. Passing opaque references into readiness
without payload validation would overstate operational readiness.

## Decision

The signing payload is one exact unencrypted PKCS#8 ECDSA private key on the
NIST P-256 curve, suitable for JOSE `ES256`. Import must consume the complete
payload. Other curves, encodings, trailing bytes and malformed keys fail
closed.

The Google registration payload is one strict UTF-8 JSON object with exactly
`version`, `provider`, `clientId` and `clientSecret`. Version is `1`, provider
is `Google`, the bounded visible-ASCII client ID ends in
`.apps.googleusercontent.com`, and the bounded secret is visible ASCII.
Unknown, duplicate, escaped, nested or missing fields fail closed.

Both validators copy only into short-lived buffers and clear those buffers.
The readiness coordinator now claims an exact resolved reference only when its
corresponding payload passes validation.

## Consequences

Format-valid evidence no longer follows from arbitrary non-empty bytes.
Validation does not issue a token, contact Google, prove that credentials are
enabled remotely, register runtime services or expose secret values.
