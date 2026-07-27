# ADR 0131: Unregistered Google callback coordinator

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The strict callback, atomic attempt state, one-use verifier and exchange port
were separate boundaries. Their ordering and ownership needed one reviewed
coordinator so invalid state cannot reach exchange and sensitive buffers are
released on every terminal path.

## Decision

Add an internal unregistered coordinator that validates normalized callback
and UTC time, hashes the raw state with SHA-256, atomically consumes the exact
attempt, then takes its provider verifier once. Error callbacks consume and
clear state without invoking exchange.

For successful code callbacks, the coordinator creates an owned code buffer,
borrows it and the verifier only for the exchange call, validates the token-free
result and disposes both buffers on success, rejection or failure. Caller
cancellation propagates. Unexpected port and validation failures map to one
generic failed outcome. Concurrent replay can invoke exchange only once.

## Consequences

The entire callback orchestration is fake-tested without HTTP or provider
credentials. No timeout is claimed here because no network adapter exists; a
future HTTP implementation must add its own explicit timeout, redirect policy
and cancellation guarantees before registration.
