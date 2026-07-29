# ADR 0194: Unregistered Google runtime startup coordinator

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Builds on: ADR 0193

## Context

The plan bootstrap deliberately accepted already-admitted configuration and
already-owned HTTP handlers. A higher boundary was needed to prove that
untrusted non-secret host configuration is loaded and aligned before any
outbound resource exists, without registering that boundary in the host.

## Decision

Add one internal, unregistered startup coordinator. It loads the existing
identity capability, PostgreSQL persistence intent and Google runtime activation
intent from one borrowed `IConfiguration`. Every load result must be valid, the
pure activation plan must be admissible, and all narrow runtime ports must be
present before a handler factory is called.

The internal factory creates the token endpoint and JWKS handlers in explicit
order. A null first result fails closed without asking for the second. A null,
failed or cancelled second result disposes the already-returned first handler.
Once both handlers exist, their ownership transfers exactly once to the
existing plan bootstrap; its established cleanup remains authoritative.

The coordinator returns the same generic bootstrap result and retains no
configuration, handler, secret or composition reference.

## Consequences

Eight generated-key, in-memory-configuration and fake-handler cases cover exact
success, disabled and malformed input, missing ports, null staged output,
factory cancellation and downstream bootstrap failure. Four focused
configuration/admission/bootstrap/builder suites pass 40 cases.

The factory has no production implementation and the coordinator is not
consumed by `Program.cs`, App or Agent. No route, runtime registration, response
serialization, listener change, production credential, real HTTP request or UI
is added.
