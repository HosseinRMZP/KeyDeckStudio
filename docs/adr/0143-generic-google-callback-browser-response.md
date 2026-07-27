# ADR 0143: Generic Google callback browser response

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

A future callback host must finish the browser interaction without exposing the
verified identity, provider response, authorization code, or internal failure
details. It must also prevent callback content from being cached and always
delete the correlation cookie.

## Decision

Define an internal framework-neutral browser-response policy. Verified,
cancelled, and failed completions map to closed outcomes with fixed bounded
ASCII plain-text bodies. The descriptor requires exact `text/plain; charset=utf-8`,
`Cache-Control: no-store`, `Referrer-Policy: no-referrer`, and
`X-Content-Type-Options: nosniff` metadata. It always includes the exact
callback-cookie deletion descriptor.

Completion validity, canonical Google issuer, status/body consistency, header
metadata, body bounds, and deletion semantics are revalidated. Diagnostics
contain neither body nor identity.

## Consequences

Focused tests cover all outcomes, identity/provider exclusion, invalid
completion, hostile descriptor mutations, and mandatory cookie deletion. No
HTTP response is emitted, and no request adapter, route, runtime registration,
network call, migration, or App/Agent reference is added.
