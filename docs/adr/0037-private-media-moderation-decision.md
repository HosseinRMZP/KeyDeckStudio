# ADR 0037: Private media moderation decision

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

An immutable intake receipt needs one exact review result, but owner input must
not author moderator identity, outcome or decision time. Approval must remain
separate from publication and public delivery.

## Decision

Record one immutable server-owned decision from a server-established trusted
human-moderator or internal-policy context. Bind it to the exact intake ID,
request ID, asset, draft revision and receipt timestamp. Reuse the shared
moderation taxonomy but accept only `Approved` or `Rejected`, paired with an
allowlisted reason code. Exact replay is idempotent and conflicting replay fails
closed.

## Consequences

Missing intake, untrusted or mismatched reviewer context, altered intake binding,
unknown outcomes, incompatible reasons and invalid timelines cannot decide.
Owner submission contains no review fields. The decision contains no free-form
notes, visibility change, URL, path or delivery authority. Even an approved
decision leaves the nested asset `Private` and `Pending`; no publication,
moderator UI, queue, route, database, network or storage implementation exists.
