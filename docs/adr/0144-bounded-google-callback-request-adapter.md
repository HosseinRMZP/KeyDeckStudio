# ADR 0144: Bounded Google callback request adapter

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The callback flow and browser-response policy had no framework-neutral boundary
that combined decoded query input with the borrowed correlation cookie while
preserving ownership and size limits.

## Decision

Add an internal unregistered request adapter over a narrow decoded-callback
interface. It accepts exactly two decoded query pairs, enforces the existing
name, value, total-character, cookie-length, availability, and UTC-time bounds,
then invokes the owned flow. Invalid input and non-cancellation failures map to
the generic failed browser response. Caller cancellation propagates.

The correlation secret is borrowed: the adapter never copies, disposes, or
retains it. Request diagnostics redact the cookie, query, and timestamp.

## Consequences

Focused fake-flow tests cover exact forwarding, every outer bound, closed
failure mapping, caller cancellation, ownership, and diagnostic redaction. No
ASP.NET type, HTTP emission, route, runtime registration, real request, network
call, migration, or App/Agent reference is added.
