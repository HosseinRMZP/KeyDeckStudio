# ADR 0156: Unregistered email sign-in coordinator

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Canonical email credentials, opaque password-verification ports, and atomic
credential lookup existed independently. A sign-in boundary was still needed
to order readiness admission, lookup, password verification, and active-account
validation without exposing account existence or retaining password material.

## Decision

Add one internal unregistered coordinator over the atomic credential repository,
a narrow account reader, and `IEmailPasswordVerifier`. It owns and disposes the
candidate password, admits only the existing `SignIn` prerequisites, validates
all loaded state, and returns an account ID only after a verified address,
verified opaque credential, matching account ownership, and active account
status. Every non-success result has the same public authentication failure;
internal rejected and unavailable states remain distinct. Caller cancellation
propagates after disposing the candidate.

## Consequences

Focused fake-only tests cover success, unknown address, wrong password,
unverified credentials, every inactive account state, ownership mismatch,
disabled prerequisites, unavailable verifier, storage failure, malformed
persisted state, and cancellation. The contract does not claim equal execution
timing between failure paths. No password algorithm, persistence adapter,
session creation, route, runtime registration, or UI is added.
