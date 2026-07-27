# ADR 0151: Owned ASP.NET Google start composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The owned ASP.NET authorization host exposed preparation while the exact start
writer was separate. Their lifetime and failure behavior needed one tested
boundary before the disabled Identity foundation could be considered complete.

## Decision

Add a synchronous start operation to the internal owned host. It checks
disposal, null input, and request cancellation before preparation. Successful
preparation is passed directly to the exact consuming response writer. Failed
preparation returns a closed result without mutating the response.

## Consequences

Deterministic `DefaultHttpContext` tests prove exact success, failed preparation
with no output, pre-cancellation with no output, and disposed-host rejection.
The composition remains internal and unregistered; no route, real server,
database change, or App/Agent reference is added.
