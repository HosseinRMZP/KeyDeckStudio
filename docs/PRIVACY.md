# Privacy

## Phase 1 local-first behavior

Phase 1 operates locally and makes no Community, AI-provider, telemetry, advertising, or analytics request. Telemetry is off by default in all phases. The application is not a keylogger.

## Data stored locally

- the selected device's versioned fingerprint;
- the Numpad 1 binding identifier, exact normalized trigger fields, enabled/repeat flags, and constrained Notepad action metadata;
- the selected-device App setting and database schema version;
- bounded rolling information/warning/error logs with common secret-bearing values redacted.

Device nicknames and assigned visual-layout identifiers are stored locally with the stable
device identity. Durable connection/last-seen history, profiles, and general action graphs
are not stored in Phase 1. The connected status, current observation time, last key, queue
count, last action result, and recent error shown by the UI are process-memory snapshots rather
than a persisted event history.

A device fingerprint uses VID/PID plus an available serial, or a normalized interface-path fallback when no reliable serial exists. Public telemetry and ordinary logs must not contain a complete device-interface path or raw serial. Runtime handles are not durable identity.

Production data is stored under `%LOCALAPPDATA%\KeyDeckStudio`. `KEYDECKSTUDIO_DATA_ROOT` is an explicit test/diagnostic override; this repository's verification flow points it to `.artifacts/manual-data` so normal user data is untouched.

## Data deliberately not stored

- typed characters, composed text, clipboard content, or raw keystroke history;
- every observed key event as an execution log;
- passwords, API keys, OBS credentials, or other plaintext secrets;
- unrelated foreground-window content;
- full device paths in normal diagnostics or exported bundles.

The last normalized key shown for capture/diagnostics is transient state, limited to physical metadata, and must not become an append-only history.

## Data sent elsewhere

Nothing is sent elsewhere in Phase 1. A future diagnostic/crash report must be opt-in per send, show a preview, redact secrets/device paths, and allow cancellation. A future Community account will require the minimum account/profile, publication, moderation, and download records described at collection time; local profiles remain local unless the user explicitly publishes them.

Future Community processing is purpose-separated: identity/session data,
Creator Profile fields, media metadata/objects, collections/social interactions,
moderation/legal evidence, and sync state have distinct access and retention
policies. Optional country and social links are never required for local
automation. Public counters are projections and cannot reveal private viewers or
reporters.

The disabled Phase A contracts describe only the minimum future identity and
profile fields. They do not collect or persist data. External identities use a
provider subject rather than an email address, session records contain bounded
lifecycle metadata, and refresh-token contracts contain a hash rather than the
credential itself.

The disabled authorization-code contracts contain only keyed hashes and a
derived PKCE challenge. Raw authorization codes, PKCE verifiers, state values,
nonces and provider tokens are neither generated nor retained by this slice.

Account-linking contracts contain verified issuer/subject identifiers only;
they contain no email-address field and perform no profile merge. Session
lifecycle policies operate on opaque IDs, UTC lifecycle timestamps and token
hashes without collecting device fingerprints or activity history.

The repository boundary exposes bounded record snapshots only. Its test-local
implementation stores data in process memory for the duration of a test and
does not write an identity database, log credential-derived values or transmit
identity data.

Startup configuration stores only opaque deployment reference IDs and capability
booleans. Its diagnostic representation redacts reference IDs and the public
origin, and the gate performs no lookup, connection or telemetry operation.

Transport-neutral requests carry opaque request/session/account IDs, bounded
timestamps and pre-hashed proof values only. Their diagnostic forms redact
provider subjects, state/nonce, PKCE, authorization and refresh proof material;
generic public failures disclose no account-existence result.

Abuse and replay contracts retain only operation metadata, opaque request IDs,
bounded timestamps, counters and hashed request fingerprints. They define no raw
IP or remote-address field, and diagnostic strings redact fingerprints. The
current thread-safe limiter and replay stores are test-only and exist only for
one test run.

The disabled admission pipeline adds no collected fields. Its diagnostic result
contains only an opaque request ID, generic outcome and internal policy stop
category; it never includes the request fingerprint or derived client-key hash.

Completion audit metadata is limited to request ID, operation category, outcome,
transition status and UTC time. Lease and completion diagnostic strings redact
the hashed fingerprint, and no request body, account data or client address is
added by this lifecycle.

Creator Profile asset references store only opaque future media IDs. Follower,
following and upload counts are explicitly non-authoritative server projections
and cannot be authored through user profile commands. The current repository is
test-only and retains profile data only for one test process; no profile is
uploaded, published or synchronized.

Public Creator Profile projection is allowlist-based. Username, display name,
bio, language, opaque avatar/banner IDs and non-authoritative counters may be
projected only after read authorization. Optional country and social links are
omitted unless explicit disclosure preferences enable each category. Account
ID, optimistic revision and viewer identity never enter the public projection.

Country and social-link disclosure choices are purpose-specific server-owned
preferences, not general tracking settings. Both default to off when a record
is absent. Only the authenticated owner may change them, and their diagnostics
redact account identifiers and chosen values.

Media uploads disclose the selected file and declared metadata only after an
explicit upload action. Quarantine scanning and transcoding are service
processing, not permission to reuse content. Camera frames stay local unless a
future feature gives a specific preview of destination and obtains consent.
Cloud sync excludes local executable paths, absolute file paths, device handles,
secrets and API keys; unresolved references remain disabled on other machines.

An optional future AI provider may receive only the user's submitted request plus the minimal schema/context the preview identifies. It must not receive a raw key history, secrets, unrelated filenames, or Community content by default. The provider can propose structured data but cannot execute or save an action; schema validation, permission analysis, preview, and confirmation occur locally.

## Retention and deletion

Users can delete bindings from the Phase 1 App. Device aliases and a Clear History operation are future features. Removing the local data directory while both App and Agent are stopped resets local state; verification data under `.artifacts/manual-data` is disposable repository-local test data. Account deletion and published-content retention rules will be implemented and disclosed before Community is enabled.

Future account export and deletion are authenticated, resumable jobs. Export
omits credentials, token hashes, internal abuse signals and other users' private
data. Deletion revokes sessions immediately, then applies documented retention
for public content, moderation evidence, financial/legal holds and backups.
Users must see what is deleted, anonymized, retained, or blocked by law before
confirmation.

The disabled export manifest allowlists only the owner's account metadata,
linked-identity metadata, Creator Profile, disclosure choices and future owned
Community records. It always excludes credentials, token hashes, secrets,
internal abuse signals and other users' data. The contract snapshots category
lists and carries no exported values, archive bytes, path or download URL.

The disabled deletion state machine records only opaque owner/workflow IDs,
coarse stage, revisions, timestamps, a session-revocation version and explicit
public-content/moderation-retention choices. Diagnostics redact identity and
decisions. It cannot delete, export, anonymize or retain any actual data.

Phase 1 rolling logs have finite per-file size and retained-file-count limits. Age-based expiry, managed crash artifacts, and user-facing deletion-failure reporting are deferred retention controls and are not claimed as implemented.

The Agent file logger excludes routine `Microsoft.Hosting.Lifetime` messages because their default content-root field can disclose a user-profile or repository path without adding Phase 1 diagnostic value. Operational component events remain bounded and pass through sensitive-value redaction.

## User controls

- Enable/Disable and the fixed emergency chord control action execution, not Windows key delivery.
- A future diagnostic export will require explicit user action and a preview of included categories; export is not implemented in Phase 1.
- Telemetry remains opt-in and independently reversible.
- Future Community publication, AI submission, webhook access, and sensitive action permissions each require separate, informed user action.
