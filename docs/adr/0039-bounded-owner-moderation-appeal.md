# ADR 0039: Bounded owner moderation appeal

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

An owner needs a safe way to challenge a Rejected private-media decision without
receiving internal decision identifiers or gaining authority to reverse review,
visibility or delivery state.

## Decision

Allow only the authenticated exact owner to appeal one exact Rejected decision.
Bind owner input through the visible asset ID, reviewed draft revision, rejection
reason and decision time. Accept one trimmed NFC plain-text statement of at most
1,000 characters. Record an immutable server-owned `Pending` receipt bound to an
idempotency request. Exact replay is idempotent and conflicting replay fails
closed.

## Consequences

Anonymous/non-owner, Approved or missing decisions, unknown reasons, stale
bindings, malformed statements and invalid timelines cannot create an appeal.
Appeal creation does not alter the Rejected decision or nested Private/Pending
asset and contains no review result, reviewer identity, intake/output detail,
URL, path or credential. No appeal review, moderator UI, notification, route,
database, network or storage implementation exists.
