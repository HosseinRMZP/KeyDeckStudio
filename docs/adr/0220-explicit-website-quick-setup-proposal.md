# ADR 0220: Explicit website proposal in Quick Setup

- Status: Accepted for Phase 1
- Date: 2026-08-01

## Context

Phase 1 already persists and launches reviewed credential-free HTTPS website
bindings through the Windows default browser. Quick Setup could not propose
that existing action from a Persian or English request.

## Decision

Extend the deterministic local parser with a typed Website proposal containing
exactly one explicit URL token. Validate and normalize that token with the
shared `ApprovedWebsitePolicy` before preview, and validate it again before the
App sends the existing `SaveWebsiteBinding` request. Reject HTTP, credentials,
malformed addresses and requests containing multiple URL tokens.

The parser never infers, searches for or connects to a website. The raw prompt
is not persisted and the Agent receives only the reviewed normalized address.
No protocol, persistence, launcher, Driver or Phase 2 feature changes.

## Consequences

- Persian and English users can assign a reviewed website from Quick Setup.
- Ambiguous or unsafe destinations fail closed before persistence.
- Browser launch still occurs only when the physical key later invokes the
  existing allowlisted action.
