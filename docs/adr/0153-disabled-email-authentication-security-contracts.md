# ADR 0153: Disabled email-authentication security contracts

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Email/password authentication was deferred until canonical identity,
password-service ownership, verification/recovery, abuse control, and
non-enumerating public behavior could be represented without implementing a
password algorithm or persisting credentials.

## Decision

Accept only bounded ASCII email identifiers and canonicalize them to lowercase;
internationalized addresses remain unsupported until a separately reviewed
policy exists. Passwords cross only caller-owned disposable byte-secret ports.
The hasher returns an opaque credential reference rather than a digest, and the
verifier accepts only that reference plus a transient secret. Verification and
recovery state stores only a canonical SHA-256 token digest with a maximum
30-minute one-use lifetime. Accounts, Email Sign-In, password service, abuse
protection, and delivery readiness are independent prerequisites. Delivery
start responses are identical whether or not an address exists.

## Consequences

Focused tests cover canonicalization, malformed addresses, opaque password
ports, owned-secret bounds, credential/recovery timelines, prerequisite gates,
redacted diagnostics, and generic public results. No password algorithm, hash,
credential store, email sender, migration, route, runtime registration, or UI
is added.
