# ADR 0199: Google runtime activation review remains blocked

- Status: Accepted; activation remains blocked
- Date: 2026-07-29
- Supersedes the blocker inventory in: ADR 0189
- Depends on: ADRs 0190-0198

## Context

The internal disabled runtime now has complete configuration admission,
ownership, one-shot startup and operation boundaries. That closes construction
and cleanup questions but does not make the current loopback health host a safe
public authentication service.

## Decision

Keep Google authenticated runtime activation blocked.

Adopt
`docs/GOOGLE_AUTHENTICATED_RUNTIME_ACTIVATION_REVIEW.md` as the current
activation checklist. A future proposal must separately decide and verify:

- fixed-endpoint handler construction;
- deployment secret resolver and four-reference provisioning/rotation;
- PostgreSQL migration and readiness ownership;
- host startup, drain and shutdown ownership;
- authorization-start and callback route/manifest changes;
- authenticated credential delivery to the desktop client;
- direct or reverse-proxied HTTPS trust;
- abuse-control storage and policy;
- production minimal-audit sink, retention/access policy and remaining
  shutdown point (readiness, startup, authorization preparation and callback
  completion outcomes are covered internally);
- target-topology acceptance.

Repository/migration readiness evidence remains necessary but is not route
authority. Likewise, an admissible activation intent and a successfully built
internal lifetime do not authorize endpoint exposure.

No single implementation change may implicitly close multiple checklist items.
Route registration and credential serialization require a new explicit ADR and
tests after their prerequisite decisions are accepted.

## Consequences

`Program.cs`, the three-route endpoint manifest, loopback HTTP listener,
unavailable readiness source and disabled public capability document remain
unchanged. No runtime registration, route, listener, response serialization,
production credential, real Google request or UI is added.

The next step requires an explicit selection of one blocked prerequisite. Until
then, implementation expansion stops at the internal unregistered boundary.
