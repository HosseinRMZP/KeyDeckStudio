# ADR 0195: One-shot Google runtime startup lifetime

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Builds on: ADR 0194

## Context

The startup coordinator returned an owned final composition but did not prevent
multiple callers from creating duplicate handler pairs or race host shutdown
against an active startup attempt. A still-unregistered lifetime boundary was
needed before any future host integration could be considered.

## Decision

Add one internal asynchronous startup lifetime with a single operation gate.
It borrows all startup inputs until the first attempt, delegates that attempt to
the existing coordinator and then clears every retained input reference.

At most one successful final composition is retained. Concurrent or later
starts observe the same generic started result without invoking the handler
factory again. Invalid startup closes the lifetime and returns one singleton
closed result. Exceptional or cancelled startup also closes the lifetime before
propagating the exception.

Disposal waits without cancellation for any active startup, clears unused
inputs, closes the lifetime and disposes the owned final composition exactly
once. Disposal before startup prevents all handler creation. Diagnostics expose
only started and closed state.

## Consequences

Eight generated-key, in-memory-configuration and fake-handler cases cover
successful idempotence, concurrent starts, closed failure, downstream cleanup,
disposal before startup, disposal racing active startup, cancellation and
redacted diagnostics. Five focused lifetime/startup/admission/bootstrap/builder
suites pass 48 cases.

The lifetime exposes no runtime operation and remains unconsumed by
`Program.cs`, App and Agent. No route, runtime registration, response
serialization, listener change, production factory, real HTTP request or UI is
added.
