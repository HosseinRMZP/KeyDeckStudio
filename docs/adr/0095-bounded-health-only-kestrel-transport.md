# ADR 0095: Bounded health-only Kestrel transport

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

The default web-server limits are broader than a two-route JSON health process
requires. Unbounded headers, slow header delivery, request bodies or upgraded
connections expand its denial-of-service surface before endpoint policy runs.

## Decision

Configure Kestrel from fixed code rather than deployment input. Request-body
consumption has a zero-byte allowance; the response middleware rejects framed
body presence generically without reading it. Requests have at most 32 headers,
16 KiB aggregate headers and an 8 KiB request line. Header receipt is capped at
five seconds, keep-alive at thirty seconds, concurrent connections at 128 and
upgraded connections at zero. Synchronous I/O and the server header are
disabled.

## Consequences

Body-bearing requests never reach a health endpoint or get read and retain the
generic public failure. These limits are intentionally appropriate only for the
disabled health host; any future Identity route must justify and test a revised
transport budget.
