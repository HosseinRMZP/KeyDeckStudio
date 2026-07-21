# Next task

## Objective

Add a disabled server-owned moderation review decision for an exact private
media intake receipt, without publication or public delivery.

## First scope

- Bind one immutable reviewer decision to the exact intake ID and complete
  submitted snapshot revision.
- Use an allowlisted outcome and bounded reason code; keep free-form reviewer
  notes and private identities out of public projections.
- Require a trusted server reviewer context and deterministic exact replay.
- Keep the asset Private even when the review outcome is approved.

## Acceptance criteria

- Missing intake, untrusted reviewer, stale/mismatched snapshot, unknown outcome
  and conflicting replay fail closed.
- Owner commands cannot author reviewer identity, outcome or decision time.
- Approval alone cannot publish, expose a URL or create delivery authority.
- No moderator UI, queue, route, database, network or storage implementation.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Publication, discovery, reports, appeals, strikes and downloads.
- PostgreSQL, deployment, cloud sync, Driver, elevation or system installation.
