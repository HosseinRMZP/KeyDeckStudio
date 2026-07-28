# ADR 0171: Protected-key authenticated-token service builder

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The owned token service accepted already constructed signing and refresh-hash
handles. A future disabled composition needs to derive those handles from
opaque protected references without retaining resolved payloads or leaking
partially constructed state.

## Decision

Add one internal unregistered builder that takes ownership of an unopened
repository after validating its inputs. It resolves distinct signing and
refresh-hash references through the existing five-second-bounded resolver,
imports exact P-256 PKCS#8 and 32-byte HMAC key payloads, and immediately
disposes each resolved secret.

Success transfers the repository and both non-exporting handles to the owned
token service. Unavailability, malformed payload, construction failure or
caller cancellation disposes the repository and every partial handle.
Programmer-invalid arguments are rejected before ownership transfer.

## Consequences

Ten generated-payload and unopened-repository cases cover success, each
closed failure stage, cancellation, input ownership, exact resolver order and
redacted diagnostics. No configured reference is added to production startup,
and no route, runtime registration, response serialization or UI exists.
