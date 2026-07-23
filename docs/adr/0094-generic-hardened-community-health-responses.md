# ADR 0094: Generic hardened Community health responses

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

Even a health-only host can leak framework identity, route/method distinctions
or browser capabilities through inconsistent headers and default error pages.

## Decision

Apply one deterministic middleware to every response. It disables caching,
browser content sniffing, framing, referrers, cross-origin resource sharing and
unused camera/microphone/geolocation capabilities. Kestrel's server header stays
disabled.

Unmatched paths and unsupported methods both return the same bounded
`{"status":"not_found"}` response with status 404 and no `Allow` header.
`HEAD` returns the same generic status with a zero-length body.

## Consequences

The public health surface reveals no route-method distinction or server brand.
The middleware adds no endpoint, authentication behavior, external I/O or
credential handling.
