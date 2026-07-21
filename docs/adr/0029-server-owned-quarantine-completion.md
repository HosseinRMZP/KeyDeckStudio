# ADR 0029: Server-owned quarantine completion

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-21

## Context

Client confirmation cannot prove which bytes reached quarantine, and releasing
reserved quota without an idempotent server fact permits duplicate release or
unaccounted size changes.

## Decision

Record completion as an immutable server-authored receipt bound to the exact
active reservation revision. The receipt contains only an opaque quarantine
object ID, server-observed byte count, server-calculated SHA-256 and UTC
completion time. Observed size must exactly match the reserved declaration and
completion must precede expiry. The first valid transition moves the reservation
to `Quarantined` and emits one quota-release instruction; exact replay emits no
second release and conflicting replay fails closed.

## Consequences

Client declarations remain separate from future detected MIME, signature,
malware and decode facts. The contract contains no storage path, URL or object
key. This phase adds only pure contracts and transitions: it does not read bytes,
contact storage, scan media, expose a route or implement persistence.
