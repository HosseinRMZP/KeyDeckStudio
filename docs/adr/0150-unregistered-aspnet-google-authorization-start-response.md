# ADR 0150: Unregistered ASP.NET Google authorization-start response

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Authorization preparation produced an owned browser correlation reference and a
reviewed Google URI, but no framework adapter could safely emit them.

## Decision

Add one internal unregistered ASP.NET authorization-start writer. It revalidates
the exact Google endpoint, an HTTPS callback path, secure cookie-write metadata,
and canonical correlation data. It writes fixed no-store headers, the secure
cookie, and one `302` location only before the response starts. It always
disposes the preparation result and clears its temporary byte copy.

## Consequences

`DefaultHttpContext` tests prove exact redirect/cookie output, cancellation,
hostile endpoint rejection, deletion-descriptor rejection, and secret disposal.
No route, middleware, registration, real server, database change, or App/Agent
reference is added.
