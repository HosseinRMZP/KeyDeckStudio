# ADR 0181: Bounded authenticated Google callback request adapter

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The owned Google callback-to-sign-in composition accepted decoded query input,
but no framework-neutral request boundary applied the exact existing callback
outer bounds before that authenticated entry.

## Decision

Extract the established callback request bounds into one internal policy shared
by the existing browser-metadata adapter and a new authenticated request
adapter. The new adapter requires the same exact correlation length and
availability, two decoded pairs, per-name and per-value limits, total decoded
character limit and UTC observation time before invoking the decoded-query
authenticated sign-in port.

The correlation secret remains borrowed and is never copied, retained or
disposed. The authenticated result remains owned by the caller. Invalid input
and non-cancellation dependency failures return the generic token-free failed
result, while caller cancellation propagates.

## Consequences

Four fake-only cases cover exact forwarding and result transfer, every outer
bound, generic dependency failure, cancellation and borrowed ownership. The
existing browser adapter uses the same policy, preventing the two internal
boundaries from drifting.

No ASP.NET host wiring, route, runtime registration, response serialization,
real request, network call or UI is added.
