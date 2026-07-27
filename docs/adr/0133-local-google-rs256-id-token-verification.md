# ADR 0133: Local Google RS256 ID-token verification

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The JWKS verifier seam did not yet prove that provider claims were accepted
only after a valid Google signing-key match and `RS256` signature. Parsing
untrusted JWKS and compact JWT data also requires explicit size, count,
algorithm and claim bounds.

## Decision

Add an immutable JWKS snapshot parser accepting at most 64 KiB and 16 unique
RSA signing keys. Each admitted key must use `RSA`, `sig` and `RS256`, have a
unique bounded key ID, a canonical 2048/3072/4096-bit modulus and a valid
canonical exponent. Unknown public JWK fields are ignored.

Add a local verifier behind the existing seam. It admits only an exact
`RS256`/`JWT` header with one known key ID, verifies the PKCS#1 SHA-256
signature before parsing claims, then requires Google's modern or legacy
issuer, the configured audience, matching `azp` when needed, bounded `sub`,
`iat`, unexpired `exp`, at most two hours of lifetime and a fixed-time match
against the stored SHA-256 nonce hash. The returned issuer is always canonical.

## Consequences

Generated test-only RSA keys cover valid signatures, attacker keys, JOSE
confusion, claim boundaries, multi-audience rules, nonce replay protection and
malformed JWKS. Compact-token buffers are cleared after verification. No key
download, cache, HTTP client, route or runtime registration was added.
