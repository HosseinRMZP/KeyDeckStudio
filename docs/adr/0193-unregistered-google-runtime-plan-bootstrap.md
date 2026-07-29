# ADR 0193: Unregistered Google runtime plan bootstrap

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Builds on: ADRs 0191 and 0192

## Context

Pure activation admission now produces all non-secret values required by the
final authenticated Google callback builder. A narrow boundary was still
needed to preserve the distinction between an admitted plan and ownership of
the token endpoint handler, JWKS handler, protected secrets, repository and
final composition.

## Decision

Add one internal, unregistered plan-to-builder bootstrap. It accepts an
admissible activation plan, explicit ownership of separate token and JWKS
handlers, and the existing narrow material, protected-reference resolver, time,
ID and entropy ports.

Before any protected-reference resolution, the bootstrap requires a complete
admissible plan and every required port. Disabled, mutated or incomplete input
returns one generic invalid result and disposes both handlers. Valid input
delegates the plan's exact four protected references, five independent
timeouts, persistence intent, Google client ID and access-token options to the
existing final builder.

The final builder remains the sole owner of all cleanup after delegation. The
bootstrap transfers its one final owned composition only when that builder
reports a complete success. Diagnostics expose only presence and validity.

## Consequences

Six generated-key and fake-HTTP cases cover successful exact delegation,
pre-resolution rejection, missing ports, downstream failure, cancellation and
redacted diagnostics. Together with admission and the final builder, 32 focused
cases pass.

The bootstrap is not consumed by `Program.cs`, App or Agent. It adds no route,
runtime registration, response serialization, listener change or UI, and it
does not create production credentials or perform real network traffic.
