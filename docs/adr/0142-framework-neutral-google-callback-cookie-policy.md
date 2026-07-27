# ADR 0142: Framework-neutral Google callback cookie policy

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The owned authorization result now contains a disposable browser correlation
reference, but a future HTTP host needs exact cookie metadata. Leaving name,
scope, security flags, lifetime, and deletion semantics to each adapter would
create inconsistent or unsafe callback behavior.

## Decision

Define an internal framework-neutral descriptor that intentionally contains no
cookie value. The only admitted cookie name is
`__Secure-KeyDeckGoogleCorrelation`; its path is the fixed Google callback path.
Every descriptor requires `Secure`, `HttpOnly`, and `SameSite=Lax`, has no
domain field, and uses UTC timestamps.

A write descriptor has a positive lifetime no longer than the five-minute
authorization attempt and requires exact equality between timestamps and
`MaxAge`. A deletion descriptor retains the exact name, path, and security
flags while using zero `MaxAge` and the Unix epoch. Validation rejects any
mutation. Preparation returns the matching write descriptor beside the owned
reference.

## Consequences

Focused tests cover exact write and deletion metadata, timestamp and lifetime
bounds, hostile field mutations, diagnostic redaction, and preparation
alignment. No ASP.NET cookie type, header emission, request parsing, route,
runtime registration, network call, migration, or App/Agent reference is added.
