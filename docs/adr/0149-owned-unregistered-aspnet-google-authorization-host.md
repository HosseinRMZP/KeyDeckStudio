# ADR 0149: Owned unregistered ASP.NET Google authorization host

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The strict ASP.NET callback adapters and owned authorization flow were separate.
The disabled foundation needed one lifetime proving their exact composition
without exposing a route or registering the future Identity feature.

## Decision

Add one internal disposable ASP.NET authorization host. It owns the existing
authorization host, exposes preparation unchanged, and handles one
`HttpContext` by using the strict request reader and reviewed response sink.
Invalid requests receive only the generic failure response. Valid request
leases are always disposed after handling, and request cancellation is checked
before any response mutation.

## Consequences

`DefaultHttpContext`, generated-key, fake-token-endpoint, and fake-JWKS tests
prove a complete callback, generic invalid-request handling, and cancellation
without output. No route, middleware, dependency-injection registration, real
server, database change, or App/Agent reference is added.
