# ADR 0096: Strict IPv4-loopback Community listener

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

The generic ASP.NET Core URL setting can bind an executable to wildcard or
external interfaces. The disabled health host has no reason to be remotely
reachable before deployment TLS and proxy policy are reviewed.

## Decision

Accept only a versioned integer port from `KeyDeckStudio:CommunityApi`. The
value must be 1024-65535; addresses and URLs are not configurable. Missing
configuration uses port 5080, while malformed or unknown settings fail startup.

Kestrel receives one code-backed IPv4-loopback, HTTP/1 listener. Code-backed
listen options override `ASPNETCORE_URLS`, preventing an environment override
from adding a wildcard listener.

## Consequences

The Phase 2D foundation is reachable only from the local machine. Remote HTTPS,
reverse-proxy trust and forwarded headers require a separate deployment
decision before any Identity route is introduced.
