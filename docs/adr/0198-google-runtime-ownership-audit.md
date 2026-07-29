# ADR 0198: Google runtime ownership audit

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Audits: ADRs 0190-0197

## Context

The internal disabled chain had reached configuration loading, pure admission,
staged handler creation, protected-reference bootstrap, one-shot ownership and
gated preparation/callback operations. Before considering any further boundary,
the complete ownership path required a bounded audit.

## Decision

Retain the existing ownership model:

- loaders and admission retain only validated non-secret values and resolve
  nothing;
- the startup factory transfers each returned handler exactly once;
- the final builder owns callback handlers, protected registration material,
  repository/data-source lifetime, signing key and refresh-hash key;
- preparation transfers its owned browser correlation result to the caller,
  while callback completion borrows that correlation reference;
- authenticated completion transfers its owned token result to the caller;
- the one-shot lifetime serializes startup, operations and disposal and clears
  retained startup/preparation values.

The audit found two concrete gaps. A factory could return the same handler
instance for both endpoint roles, causing eventual double disposal. The final
builder now rejects that alias before reference resolution, and every
pre-builder cleanup path disposes an aliased pair once. Also, cancellation
could arrive after the token handler was returned but before JWKS creation; the
startup coordinator now rechecks cancellation at that boundary and releases
the partial handler.

## Consequences

Three fake-only regression cases cover direct final-builder alias rejection,
disabled-bootstrap alias cleanup and cancellation between staged handler
creation. Five focused lifetime/startup/admission/bootstrap/builder suites pass
56 cases.

No additional ownership gap was found in protected secret, repository,
data-source, key, correlation or owned-result cleanup. This audit does not
authorize activation. The chain remains unconsumed by `Program.cs`, App and
Agent and adds no route, runtime registration, response serialization, listener
change, production handler or UI.
