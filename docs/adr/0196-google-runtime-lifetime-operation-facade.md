# ADR 0196: Google runtime lifetime operation facade

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADR 0195

## Context

The one-shot lifetime safely owned startup but intentionally exposed no way to
exercise the final composition. Any future adapter would otherwise need to
escape that lifetime or race disposal against preparation and callback work.

## Decision

Add internal preparation and authenticated callback-completion operations
directly to the one-shot lifetime. Both use the same gate as startup and
disposal for their full asynchronous duration.

Operations are admitted only while the lifetime is started and its final
composition is present. Preparation returns the existing generic null result
before startup and after closure. Callback completion returns the existing
owned generic failed result in those states.

Successful forwarding delegates to the final composition unchanged. The
callback correlation reference remains borrowed: the lifetime and downstream
flow do not dispose it. Disposal waits without cancellation for an active
operation before releasing the composition and its handlers.

## Consequences

Four additional generated-key and fake-HTTP cases cover closed operations,
successful preparation, borrowed callback correlation and disposal waiting for
an active token exchange. The lifetime suite passes 12 cases and five focused
lifetime/startup/admission/bootstrap/builder suites pass 52 cases.

The facade is internal and unconsumed by `Program.cs`, App and Agent. It adds no
route, runtime registration, response serialization, listener change, real HTTP
request or UI.

Preparation still accepts a full request containing public origin and client
ID. A following hardening step must bind those values to the exact admitted
startup plan before any future host adapter is considered.
