# ADR 0152: Pure Guest Mode account boundary

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Local automation must remain usable without an account, while every cloud,
upload, public-publishing, and social mutation requires an authenticated active
account plus its independent feature gate.

## Decision

Add a pure account-boundary policy with explicit local and remote operations.
The four local operation groups are allowed for Guest Mode even when every
future account capability is disabled. Remote operations first require the
Accounts gate, then their independent Community, Uploads, Social, or Cloud Sync
gate, and finally matching authenticated evidence for one active account.

## Consequences

Focused tests cover every local and remote operation, independent gates,
anonymous callers, mismatched ownership, unavailable accounts, and malformed
caller evidence. The policy has no runtime registration, network behavior,
persistence, UI, or effect on existing local Phase 1 execution.
