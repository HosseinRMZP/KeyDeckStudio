# ADR 0040: Independent moderation appeal resolution

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

A Pending owner appeal needs one reviewable result without allowing the original
reviewer, an automated service or owner input to decide the appeal. Overturning
must remain separate from publication and mutation of the original record.

## Decision

Require a server-established trusted human moderator whose opaque reviewer ID is
different from the original decision reviewer. Bind one immutable resolution to
the exact appeal ID/request, original decision ID, asset, draft revision and both
timestamps. Accept only Upheld, Overturned or NeedsMoreInformation with a
compatible closed reason. Exact replay is idempotent; conflict fails closed.

## Consequences

Missing/non-Pending appeals, untrusted or automated reviewers, same-reviewer
resolution, altered bindings, unknown outcome/reason pairs and invalid timelines
fail closed. Owner input contains no resolution facts. Resolution leaves the
original Rejected decision, Pending appeal and nested Private/Pending asset
unchanged; even Overturned grants no publication or delivery authority. No UI,
notification, route, database, network or storage implementation exists.
