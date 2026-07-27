# ADR 0146: Fake-only Google callback host coordinator

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The bounded request adapter and exact response writer were independently
verified but lacked one host-level orchestration boundary proving their order,
cancellation, and ownership together.

## Decision

Add one internal fake-only coordinator. It checks request, sink, and
cancellation before invoking the bounded request adapter, then writes the
resulting reviewed descriptor exactly once through the response writer.

The coordinator never copies or disposes the borrowed correlation secret.
Cancellation before or during the flow writes no response. Sink failures
propagate without retrying the flow or cookie deletion.

## Consequences

Focused fake-port tests cover exact end-to-end order, invalid-input generic
failure, pre-cancellation, flow cancellation, borrowed-secret ownership, sink
failure, and single deletion. No ASP.NET type, route, real response, runtime
registration, network call, migration, or App/Agent reference is added.
