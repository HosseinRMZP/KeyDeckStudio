# ADR 0197: Bind Google preparation to admitted values

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADRs 0193 and 0196

## Context

The operation facade initially accepted the existing full preparation request.
Although downstream validation rejected malformed values, a caller could still
provide a different valid public origin or Google client ID than the values
aligned during startup admission.

## Decision

Carry the exact admitted public HTTPS origin and expected Google client ID in
the successful internal bootstrap result alongside the owned final composition.
An invalid result carries none of the three values, and diagnostics remain
fully redacted.

After successful startup, the one-shot lifetime retains an immutable binding
containing only those two non-secret values. Failure and disposal clear it. The
lifetime preparation operation now accepts a new narrow internal request with
only the caller-specific desktop loopback redirect and PKCE challenge. It
constructs the existing full request under the lifetime gate using the admitted
binding.

The full preparation request no longer crosses the lifetime operation boundary,
so a future caller cannot select an alternate origin or client ID.

## Consequences

The existing bootstrap and startup success cases assert exact internal transfer.
One additional generated-key case mutates both configuration values after
startup and proves the resulting authorization URI still uses the originally
admitted origin and client ID. Reflection also confirms the narrow request
exposes neither field.

The lifetime suite passes 13 cases and five focused
lifetime/startup/admission/bootstrap/builder suites pass 53 cases. The chain
remains internal and unconsumed by `Program.cs`, App and Agent. No route,
runtime registration, response serialization, listener change, real HTTP
request or UI is added.
