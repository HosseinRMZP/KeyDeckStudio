# ADR 0145: Framework-neutral Google callback response writer

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The reviewed browser-response descriptor still needed a deterministic boundary
for a future HTTP host. Header, cookie, and body order must not vary between
adapters or be retried after a partial mutation.

## Decision

Add an internal framework-neutral response sink and writer. The writer
revalidates the complete descriptor before mutation, checks cancellation, then
writes status, the four fixed headers, one exact cookie deletion, and finally
the bounded ASCII body. Body bytes are borrowed only for the asynchronous call
and cleared afterward.

Sink failures propagate and are never retried. A failure before deletion writes
no body; a body failure occurs only after exactly one deletion request.

## Consequences

Focused fake-sink tests cover all outcomes, exact order and values, invalid
descriptor and pre-cancellation non-mutation, header failure, body failure, and
single deletion. No ASP.NET type, real response, route, runtime registration,
network call, migration, or App/Agent reference is added.
