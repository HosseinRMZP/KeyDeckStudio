# ADR 0162: Provider-neutral authenticated-session bootstrap

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

Email and provider authentication can identify an exact active account, but a
future authenticated response also needs one new server session and the first
hashed refresh-token record. Creating those rows separately would permit a
partial session or orphan refresh family, and accepting plaintext refresh
credentials at this boundary would mix credential issuance with persistence.

## Decision

Add an internal, unregistered coordinator over two narrow ports. A material
source supplies independent opaque session, family, and refresh-record IDs plus
only an already-hashed refresh value and bounded expiry metadata. An atomic
writer must compare the complete expected active-account snapshot and insert
the session and refresh record together or change nothing.

The coordinator validates all source output, requires a maximum 30-day session,
requires refresh expiry to remain inside the session, and returns only redacted
opaque session/family IDs after `Created` or exact `AlreadyApplied`. Changed
accounts, collisions, malformed material, dependency failures, and unknown
writer outcomes fail closed. Test fakes are the only implementations.

## Consequences

Focused tests prove exact success, replay, one concurrency winner, inactive and
changed-account rejection, malformed material and ID rejection, atomic rollback,
cancellation, and redacted contracts. No refresh credential is generated or
returned, and no persistence adapter, migration, route, runtime registration,
password behavior, or UI is added. A future boundary must own the raw refresh
credential lifecycle before this contract can support an authenticated response.
