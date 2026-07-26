# ADR 0123: Owned non-exporting ES256 signing handle

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

Format validation alone does not provide a safe ownership boundary for future
token signing. Repeatedly exposing or importing private bytes would extend
their lifetime and invite accidental export or logging.

## Decision

Add an unregistered disposable handle that imports only the exact reviewed
PKCS#8 P-256 payload and retains the private key inside `ECDsa`. It exposes no
export method and signs only a 1-16384 byte caller-owned input with SHA-256,
writing the exact 64-byte IEEE P1363 signature required by JOSE `ES256`.

Signing and disposal are serialized. Disposal releases the cryptographic key,
and later use fails. Import and result diagnostics expose only generic state;
temporary private-key bytes are cleared by the shared importer.

## Consequences

The cryptographic primitive can now be owned and tested independently, but no
JWS/JWT envelope, claim, issuer, audience, lifetime, rotation, endpoint or
runtime registration exists.
