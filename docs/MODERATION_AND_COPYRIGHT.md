# Moderation and copyright architecture

## Status and principles

Future Community design only. Public user-generated content remains disabled.
The product ships no third-party game, film, music or brand media without a
documented license. A signature, popularity or payment never bypasses safety,
copyright or malware review.

## Models

`ContentReport`, `CopyrightClaim`, `TakedownRequest`, `CounterNotice`,
`ModerationAction`, `UserStrike`, `BannedContentHash`, and `AuditEvent` use opaque
IDs, state/version, actor/subject references, reason codes, evidence references,
UTC timestamps and appeal/legal-hold fields. Sensitive claimant information is
segregated from public asset metadata and access-audited.

Report reasons are Copyright, Hate, Harassment, Violence, SexualContent,
Malware, Spam, Privacy, Impersonation and Other. User text and URLs are untrusted,
bounded and never rendered as active HTML.

## Publication and enforcement

Uploaders must affirm ownership, publication permission, or an acceptable
license and provide a source declaration. This attestation is evidence, not
automatic clearance. Assets can remain private while processing, but private
storage still receives malware/type checks.

Reports are rate-limited, deduplicated for counters and triaged by severity.
High-risk or matched banned hashes quarantine content pending review. Moderator
actions require reason, policy version and audit entry. Removed bytes are denied
at the delivery layer, not merely hidden from search.

A configurable strike policy may recommend restrictions. Three strikes are not
an automatic MVP ban: human review considers severity, reversals, related
accounts, timing and legal requirements. Malware and imminent-safety cases may
use immediate temporary containment with later review.

## Copyright workflow

Takedown requests require authenticated claimant contact, work identification,
location, good-faith statements and jurisdiction-specific declarations.
Validation may request more information before disabling content. The owner is
notified where lawful and may submit a counter-notice. Restoration/deletion
timers, repeat-infringer policy, legal holds and appeals are configurable and
reviewed by qualified counsel before launch.

Hashes help detect exact reuploads but do not decide ownership or fair use.
`BannedContentHash` records scope, source, confidence, expiry and reviewer; it is
never a universal copyright oracle.

## Transparency and privacy

Creators see moderation state, actionable reasons and appeal routes without
exposing reporter identities or internal abuse signals. Staff access is
least-privilege and audited. Retention separates operational evidence, legal
holds and deleted account data. Public counters never reveal private reports.
