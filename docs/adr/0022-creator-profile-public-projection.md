# ADR 0022: Gated Creator Profile public projection

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Returning the stored Creator Profile aggregate would disclose account ownership,
internal revision and optional fields without an explicit visibility decision.

## Decision

Authorize owner and public reads separately. Every read requires Accounts; a
non-owner public read also requires Community, active account state and public
profile visibility. Bind authorization to the exact account and revision. Build
an allowlisted public projection with no owner ID or revision, and disclose
country/social links only through explicit preferences.

## Consequences

Future endpoints must map internal denial reasons to generic public responses
and may return only the public projection. This phase adds pure contracts and
tests only; no route, publication or discovery behavior is enabled.
