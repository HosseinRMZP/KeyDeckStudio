# ADR 0148: Unregistered ASP.NET Google callback adapters

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The reviewed Google callback flow remained framework-neutral and fake-only. A
future host needs a narrow boundary that can copy one callback request into
owned validated data and emit the already reviewed browser response without
reading unrelated request content.

## Decision

Add internal, unregistered ASP.NET request-reader and response-sink adapters.
The reader accepts only an exact HTTPS `GET` callback path, exactly one
canonical correlation cookie, and two bounded single-value decoded query
fields. It never reads the form or body. Its disposable lease owns and clears
the copied correlation secret. The response sink rejects started responses,
revalidates exact cookie deletion, and is used through the existing fixed
response writer.

## Consequences

`DefaultHttpContext` tests prove strict rejection, no body access, secret
disposal, fixed response metadata, and exact secure cookie deletion. No route,
middleware, dependency-injection registration, real request, database change,
or App/Agent reference is added.
