# ADR 0180: Decoded-query authenticated sign-in entry

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The owned callback-to-sign-in composition accepted a normalized callback, while
the owned Google callback flow already contained server-owned correlation
resolution and strict decoded-query parsing. Bypassing that existing boundary
would duplicate parser and replay behavior.

## Decision

Extend the internal owned callback port and callback-to-sign-in composition with
a decoded-query completion entry. It delegates the borrowed correlation secret,
decoded pairs and observed time directly to the existing owned callback flow,
then applies the same verified-result admission and external sign-in path under
the same operation/disposal gate.

The correlation reference remains borrowed: the higher composition does not
copy, retain or dispose it. Closed results, replay and dependency exceptions are
generic and token-free; caller cancellation propagates.

## Consequences

Five additional fake-only cases cover exact borrowed forwarding, closed result,
replay, dependency failure and pre-cancellation. The complete focused
callback-to-sign-in suite now has fifteen cases.

No request adapter, ASP.NET host wiring, route, runtime registration, response
serialization or UI is added.
