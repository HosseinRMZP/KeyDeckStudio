# ADR 0135: Fixed HTTPS Google JWKS source

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The cache source seam had no network implementation. A future source must not
accept caller-controlled destinations, redirects, unbounded responses or
indefinite waits, and must respect Google's standard HTTP cache directives.

## Decision

Add an internal unregistered source fixed to the reviewed Google Discovery
`jwks_uri`, `https://www.googleapis.com/oauth2/v3/certs`. The hardened default
handler disables redirects, cookies, credentials and decompression and bounds
connection and response-header handling.

Each request is an unauthenticated HTTPS `GET` accepting JSON, with an explicit
100 ms through 10 second timeout linked to caller cancellation. Only `200 OK`
from the exact final URI is accepted. Content must be unencoded
`application/json` with no parameters other than optional UTF-8 charset and an
empty-to-64-KiB bounded stream. A successful response also requires usable
`max-age`, reduced by `Age`, with one-minute minimum and 24-hour cap. All other
transport, status, redirect, content and cache outcomes are unavailable.

## Consequences

All tests use an injected fake `HttpMessageHandler`; no real request is made.
They cover exact request shape, redirects, final-URI changes, status/content/
cache failures, declared and streamed overflow, timeout, caller cancellation
and hardened handler settings. The source remains unregistered.
