# ADR 0136: Fixed HTTPS Google token-endpoint transport

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The reviewed Google code-exchange coordinator had only a transport seam. A
future transport must not accept a caller-controlled endpoint, expose provider
credentials, retain token responses, follow redirects, read unbounded content
or wait indefinitely.

## Decision

Add an internal unregistered transport fixed to the Google Discovery token
endpoint, `https://oauth2.googleapis.com/token`. It resolves the exact protected
Google registration reference through the existing bounded resolver, validates
the versioned registration payload and requires its client ID to match the
reviewed expected client ID.

Each exchange sends one HTTPS `POST` containing exactly `code`, `client_id`,
`client_secret`, `code_verifier`, `grant_type=authorization_code` and the exact
consumed loopback `redirect_uri`. Sensitive form bytes are owned and zeroed
after the request. The hardened default handler disables redirects, cookies,
credentials and decompression.

Caller cancellation propagates. Secret resolution and HTTP execution have
separate explicit bounds. Only `200 OK` from the exact final endpoint with
unencoded JSON and a non-empty response of at most 4096 bytes succeeds. Ordinary
provider `4xx` rejection is distinct from timeout, throttling, redirect and
server unavailability. Error bodies are not read or exposed.

## Consequences

All verification uses injected fake resolvers and HTTP handlers; no real Google
request is made. Tests cover the exact form and endpoint, reference disposal,
client-ID mismatch, invalid registration, status mapping, redirect/final-URI
changes, response headers and size, timeout, caller cancellation, sensitive
form disposal and hardened handler settings. The transport remains unregistered
and no route, migration, App/Agent reference or durable credential is added.
