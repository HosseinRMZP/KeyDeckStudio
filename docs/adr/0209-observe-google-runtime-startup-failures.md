# ADR 0209: Observe Google runtime startup failures after cleanup

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADRs 0206 and 0208
- Depends on: ADR 0202

## Context

Accepted startup is audited, but closed, failed and cancelled startup attempts
were not. These outcomes occur after the host lifetime has already started and
awaited owned cleanup, so audit availability can no longer protect a
pre-transition boundary or safely change the original result.

## Decision

After readiness admission and its audit succeed, observe every host startup
outcome with one value-free `RuntimeStartup` event:

- a generic closed result maps to `Rejected`;
- an `OperationCanceledException` maps to `Cancelled`; and
- every other exception maps to `Failed`.

The existing `Accepted` behavior remains unchanged. Failure outcomes are
written only after the host's fail-closed cleanup completes. Observation uses
the bounded writer with an uncancelled token so caller cancellation cannot
prevent the bounded attempt.

Unavailable delivery is best effort at this post-cleanup point: it does not
replace the generic closed result, caller cancellation or the original
exception. The gate still closes and retains its existing idempotent disposal
contract.

## Consequences

Fake-only tests prove a rejected startup is observed after both handlers are
disposed and a failed audit write cannot replace the original startup
exception. The event remains free of identifiers, values and exception text.

Authorization preparation, callback completion and shutdown audit points
remain separate decisions. No production sink, retention/access policy,
file/database/network write, runtime registration, `IHostedService`, route,
listener, response serialization, Driver or UI is added.
