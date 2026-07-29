# ADR 0190: Disabled Google authenticated runtime activation intent

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

ADR 0189 rejected direct runtime activation and limited the next step to one
strict non-secret contract capable of carrying the protected references and
independent bounds required by the final authenticated Google builder.

## Decision

Add the version-one
`CommunityGoogleAuthenticatedRuntimeActivationIntent` and its strict loader
under the independent
`KeyDeckStudio:GoogleAuthenticatedRuntimeActivation` section.

An absent section is valid and disabled. A configured section requires four
complete and pairwise-distinct protected references for provider registration,
PostgreSQL connection, ES256 signing and refresh hashing. It also requires all
five timeout values in milliseconds. Registration, connection and key
resolution are bounded to 1-5000 ms; token and JWKS requests are bounded to
100-10000 ms, matching the existing downstream policies.

Unknown, missing, partial, malformed, duplicate or out-of-range input returns
one invalid disabled result. Reference identifiers and timeout values are
redacted from diagnostics. The loader resolves no reference and retains no
secret payload.

## Consequences

Thirty-eight focused cases cover disabled loading, exact transfer,
public-record revalidation, every required field, hostile settings, invalid and
duplicate references, scalar bounds and diagnostic redaction. The complete
normal Integration suite passes 897 tests with three explicit external cases
skipped.

`Program.cs`, App and Agent do not consume this intent. No route, runtime
registration, response serialization, listener change, secret resolution,
network request or UI is added.

Before any runtime construction, a separate pure admission decision must align
this intent with the existing identity capability and persistence intent
configurations. That alignment still does not authorize route exposure.
