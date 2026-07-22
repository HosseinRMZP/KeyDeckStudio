# Security and threat model

## Security posture for Phase 0/1

KeyDeck Studio runs unelevated in one Windows interactive session. Phase 1 performs local Raw Input observation, per-device binding evaluation, local persistence, `CurrentUserOnly` IPC with a session-derived name, and constrained local actions. The session name is isolation metadata rather than client-session authorization, and the pipe does not authenticate mutually distrusting applications that already run as the same Windows user. A reviewed extension can delegate a bounded credential-free `HTTPS` address to the default browser; KeyDeck Studio performs no network request itself. Community, online AI, pack import, arbitrary network actions, plugins, shell/PowerShell, global blocking hooks, and Drivers remain absent. No Driver or certificate is generated or installed.

The program is not a keylogger. It does not translate input into typed text, retain raw keystroke history, or include typed content in diagnostics.

## Assets

- integrity of bindings, selected device, and operational state;
- availability of the input/action loop and emergency disable path;
- Windows user identity and the App-Agent IPC channel;
- future secrets such as OBS or AI credentials;
- local profile/database content and imported media;
- user privacy, especially keyboard and device metadata.

## Trust boundaries

1. Windows messages and device metadata entering the Agent.
2. WPF App messages crossing a per-user Named Pipe into the Agent.
3. SQLite/JSON loaded from a user-writable local store.
4. Process paths and arguments crossing into Windows process launch.
5. Future packs, media, webhooks, AI responses, and Community services crossing network/archive boundaries.

The local database is not trusted merely because it is local: malware or another process running as the same user can edit it. Same-user compromise is not a boundary KeyDeck Studio can fully defend, but validation limits impact and avoids accidental privilege amplification.

## Threats and controls

| Threat | Impact | Required controls |
|---|---|---|
| Raw Input storm or key repeat | CPU/memory exhaustion, repeated action | bounded non-blocking input boundary, repeat suppression, overflow counter |
| Keyboard logging concern | sensitive text disclosure | no character translation, no raw history, metadata-only diagnostics, per-key tracing off in Release |
| Device spoof/reconnect ambiguity | wrong keyboard triggers action | versioned stable fingerprint and fail-closed handle replacement; nicknames are cosmetic only, while explicit multi-key pairing and ambiguity warnings remain deferred |
| Named Pipe hijacking or confused deputy | unauthorized binding/action | `CurrentUserOnly`, session-scoped name, single Agent, version/length/schema validation, request IDs; same-user processes remain trusted peers |
| Local database tampering | arbitrary or malformed action | validate on load, allow known Phase 1 action type, separate executable/arguments, transactional migrations, do not deserialize runtime types |
| Command/process argument injection | unintended code execution | no shell concatenation, structured arguments, canonical executable validation, explicit user preview/consent |
| Unsafe URI or malicious webhook | credential theft, SSRF | the current website leaf accepts normalized credential-free HTTPS only and delegates it to the default browser without an in-process network client; webhooks and arbitrary network requests remain absent |
| Secret leakage | account compromise | store secret reference only, Credential Manager/DPAPI, structured redaction, never log request headers/passwords |
| Malicious pack/path traversal/zip bomb (future) | overwrite or denial of service | inert streaming inspection, canonical path containment, size/file/ratio caps, extension and hash checks, explicit permission preview |
| Untrusted media (future) | parser exploit or resource exhaustion | type/size checks, isolated failure, bounded decode, no active content, patched platform decoders |
| Infinite/cyclic action graph (future) | unavailable Agent | future schema/depth/node caps, cycle detection, bounded parallelism, timeout/cancellation; no graph loader in Phase 1 |
| Prompt injection (future) | unintended action proposal | AI returns data only, strict schema/domain/permission validation, preview and confirmation; pack text never becomes instruction |
| Privilege escalation | system compromise | unelevated App/Agent, no service, no broad ACL, separately reviewed future privileged helper |
| Exclusive-input failure | user lockout | Phase 1 observation only, fixed emergency toggle, future hook fail-open, Driver work requires separate approval/recovery plan |

## Phase 1 mandatory controls

- Only normalized trigger metadata needed by active binding evaluation may cross the input pipeline.
- Disabled means no binding action is executed. Device bookkeeping, an active foreground capture, and the emergency shortcut continue.
- `Ctrl+Alt+Shift+F12` toggles on the first non-repeat F12 key-down: Enabled/Paused becomes Disabled; Disabled becomes Enabled. It is fixed and non-configurable in Phase 1; any future replacement must be proven registered before this default can be removed.
- Phase 1 provides no input simulation or low-level hook. Any later injected-input feature must carry provenance and prevent recursive retriggering before it can be enabled.
- Named Pipe messages have a small explicit maximum frame size, protocol version, allowlisted message types, and validation before dispatch.
- Normal UI/log messages do not include complete device interface paths or typed text; common password/API-key/token/authorization fragments are redacted before rolling-file persistence.
- Network requests, once introduced, require cancellation, finite timeout, controlled redirects, and HTTPS for remote Community hosts.
- Website bindings are bounded, normalized, credential-free absolute `HTTPS` URIs. They are validated at UI/Core, IPC, persistence-load, and execution boundaries and are never logged as typed input or fetched by the App/Agent.
- The Agent and App must not request Administrator rights for normal operation.

## Future pack and Community boundary

Community content is always untrusted. A downloaded `.keydeckpack` must be inspectable without extracting outside an isolated staging directory and without executing code. Executable, DLL, PowerShell, Batch, JavaScript, native plugin, symlink/reparse-point, and alternate-stream content is rejected. `ShellCommand` and `PluginExecution` permissions are forbidden for Community packs by default. Signatures add provenance; they do not replace validation or user consent.

Future authentication treats the Desktop as an OAuth public client: system
browser, Authorization Code with PKCE, exact loopback redirect, short-lived
access tokens, refresh-token rotation/reuse detection and protected Windows
credential storage. No Desktop secret or permanent Google ID-token session is
allowed. Account linking requires recent authentication; logout-all and account
deletion revoke session families.

The first disabled Phase A implementation is an inert Identity contract
assembly whose only project dependency is Core's shared future taxonomy. It
validates schema version, opaque IDs, bounded text,
UTC timelines, enums and HTTPS creator links. Refresh-token records expose only
a hash and redact that hash from diagnostic string output. No plaintext
password/access/refresh-token field, API listener, provider call, persistence
adapter, signing key or network dependency has been introduced.

The disabled authorization contracts accept S256 only, unpadded bounded
Base64url proof values, an explicit non-privileged loopback-IP port, and a
bounded callback path. Redirect strings are compared exactly. Authorization
codes expire within ten minutes and transition to consumed once; concurrent
test-fake attempts prove a single winner. Secret-derived comparisons are
fixed-time, diagnostic strings redact hashes/challenges, and refresh-token reuse
produces a family-wide revocation request. Production persistence and token
generation remain absent.

Account-linking policy never treats email as proof of identity: only the exact
verified provider issuer and subject may identify a link. Conflicting ownership
fails closed, sensitive link/unlink operations require recent authentication,
and the final usable identity cannot be removed. Session transitions bound
snapshot sizes, reject cross-account input, increment security state on
logout-all, require distinct refresh-token successors, and apply idempotent
family revocation. No production repository or transaction boundary exists yet.

The Identity repository contract now requires atomic all-or-nothing use-case
commits and uniqueness for exact issuer/subject links and hashed token records.
The only implementation is test-local and thread-safe. Concurrency tests prove
single winners for create/link and refresh rotation; cancellation and injected
failures prove unchanged snapshots. No database adapter, connection string,
migration, remote endpoint or production token material was added.

Identity startup is now guarded by an inert fail-closed configuration model.
All capabilities default off and are evaluated independently. Protected
configuration contains opaque reference IDs rather than key/client-secret
values, and diagnostic text reveals only present/missing state. The gate rejects
invalid versions, malformed references, HTTP/loopback origins and incomplete
prerequisites. It has no host or side effects, so a synthetic ready result in a
unit test cannot open a listener or enable Accounts in the App.

Transport-neutral Identity API contracts now fail closed on unsupported
versions, empty correlation IDs, stale/future/oversized requests, invalid
redirects and malformed or reused proof material. State and nonce hashes must be
independent. Sensitive request diagnostics redact hashes, challenges, callback
identity and redemption data. Public outcomes cannot distinguish missing
accounts, provider conflicts or token state. These contracts have no transport
adapter, routing table or execution path.

Identity abuse protection now assigns independent bounded fixed-window budgets
to each transport-neutral operation. Public throttling metadata contains only a
generic temporary-unavailability code and bounded retry delay. Replay policy
atomically distinguishes first registration, concurrent work, completed replay,
mismatched request-ID reuse and expiry using only hashed fingerprints. Raw
network addresses are absent from contracts and diagnostics. Production rate
limit storage, HTTP middleware and distributed coordination remain absent.

Identity request admission now has one deterministic fail-closed order:
cancellation, startup readiness, typed contract validation, then atomic replay
and rate-limit consumption. The combined boundary prevents partial state when
either protection rejects. Only internal reasons distinguish the stop point;
transport-safe results remain generic. The test implementation proves blocked,
invalid, replayed and throttled requests cannot consume downstream state.

An accepted request now carries a maximum two-minute completion lease. Replay
is completed only for a reported successful atomic domain commit or a terminal
failure; retryable failure releases replay without refunding its abuse permit.
Exact duplicate completion is idempotent, a different later outcome is a
conflict, and expired/mismatched leases cannot mutate active state. This is a
contract and test fake only; no domain operation is executed here.

Creator Profile writes now use one atomic ownership/username boundary and an
exact optimistic revision. Lowercase normalized usernames are unique, stale
updates fail closed, and failure before commit preserves both the profile and
username reservation. User-facing create/update contracts contain no projected
counter fields. Avatar/banner references are opaque IDs with no local path or
remote URL, and mutable social-link input is snapshotted before storage.

Creator Profile read authorization distinguishes owner, authenticated non-owner
and anonymous contexts without exposing those internal reasons as a transport
result. Every read requires Accounts; non-owner projection also requires
Community, an active account and public visibility. The decision is bound to the
exact account and profile revision so it cannot be reused after an update or for
another profile. Public projection contains neither owner ID nor revision.

Creator Profile disclosure preferences use a separate owner-authenticated,
optimistically versioned repository boundary. Anonymous and cross-account
mutations return a generic denial before state changes. Concurrent updates have
one revision winner, cancellation is observed before mutation, and commit
failure preserves the prior state. Missing preference state fails private.

Account deletion now has a pure revisioned workflow contract. Owner request and
cancellation require recent authentication. Cleanup cannot become eligible
until a positive session-revocation security version and an explicit retention
decision are recorded. Stale revisions, mismatched workflows and replays are
deterministic; legal holds block completion. No transition performs deletion.

Account export uses a separate owner-authenticated, expiring workflow. A
snapshotted allowlist manifest must include every mandatory exclusion category.
Transitions reject stale revisions, mismatched workflows and late operations;
exact replay is idempotent. State and completion records contain no artifact
path, download URL, token, secret or credential.

The Phase A cross-workflow capability policy centralizes feature-gate and
account-status checks before future domain handlers. Disabled Accounts blocks
every operation. Suspended and deletion-pending accounts may revoke sessions but
cannot start unrelated profile, linking, export or deletion work; deleted
accounts authorize nothing. All policy denials share one public error shape.

Private upload admission reuses the Core future `MediaAssetType` and
`ContentVisibility` taxonomy rather than creating alternate wire values.
Accounts and Uploads are independent fail-closed gates; owner and active account
must match, visibility must be Private, and declared extension/MIME/size must
match the initial allowlist. Claims are never treated as detected media facts,
and the contract contains no filename, path, URL, object key or bytes.

Private-upload reservations atomically bind admitted metadata to request and
reservation IDs before any future transfer authority exists. Per-owner active
count and declared-byte quotas are updated in the same commit. Exact replay
returns prior state; conflicting replay, quota races, stale revisions and
non-owner cancellation fail closed. Cancellation, expiry and injected commit
failure cannot leak quota. No production repository or transfer token exists.

Quarantine completion is represented only by a server-authored receipt bound to
the exact active reservation revision. Its opaque object ID, observed byte count
and server-calculated SHA-256 are redacted from diagnostics. Completion before
expiry releases quota once; stale, mismatched, late and conflicting inputs fail
closed. Client input cannot assert detected MIME, malware or scan results, and
no storage or scanner integration exists.

Quarantine inspection facts are server-owned and bind detected MIME, signature
agreement, malware outcome and bounded decode outcome to that exact completion.
Zero-valued, unknown and failed inspection outcomes cannot pass the processing
gate. Exact replay is deterministic, conflict fails closed, and diagnostics
redact target IDs and detected MIME. No client command carries these facts.

Extracted media metadata is also server-owned and binds to the exact accepted
inspection. Absolute validation bounds duration, streams and dimensions before
type-specific policy. Audio cannot carry video dimensions; video requires one
bounded video stream and positive bounded dimensions. Out-of-policy metadata is
rejected by default, and client commands cannot author extracted values.

Media processing leases are server-generated from accepted metadata and use
closed versioned profiles. Every lease snapshots bounded time, memory, output
bytes, attempts and expiry. No executable, argument, codec or path is present.
Completion and expiry require exact revisions; late and conflicting observations
fail closed. These limits are contracts only and do not claim a worker sandbox.

Derived-output manifests are server-owned and bind exact required role sets to a
successfully completed lease revision. Distinct opaque object IDs, positive
observed sizes and lowercase server SHA-256 values are mandatory; total bytes
cannot exceed the lease snapshot. Collections are copied before retention and
diagnostics redact IDs, sizes and hashes. No client command selects outputs.

Processed-media asset drafts remain owner-bound, Private and moderation Pending.
They snapshot only required opaque output references from the exact manifest and
start at optimistic revision one. Public/Unlisted visibility, approval, owner or
type substitution, stale manifest binding and output replacement fail closed.
No public delivery or moderation execution path exists.

Private draft metadata edits require an authenticated exact owner and exact
optimistic revision. Owner text is trimmed, NFC-normalized and bounded; tags are
lowercase, distinct, allowlisted Unicode words copied before retention. Explicit
source and license declarations must be a compatible pair. The command excludes
server processing facts, output references, owner mutation, visibility,
moderation and counters; stale or conflicting edits fail closed.

Moderation intake is only an immutable server receipt for an authenticated
exact-owner request. It binds the exact draft revision, manifest/job facts,
processed outputs and owner metadata snapshot. Missing metadata, changed
snapshots, stale revisions, invalid timelines and conflicting replay fail
closed. Receipt creation does not change Private visibility or Pending
moderation and grants no queue, reviewer, decision or delivery authority.

Moderation decisions are immutable server facts bound to one exact intake and a
server-established trusted reviewer authorization revision. Owner requests carry
no reviewer, outcome, reason or decision-time fields. Only Approved/Rejected and
compatible closed reason codes validate; unknown values, stale bindings and
conflicting replay fail closed. Reviewer IDs stay private, free-form notes are
excluded, and approval alone changes neither visibility nor delivery authority.

Owner moderation-result reads require the authenticated exact asset owner. The
authorization snapshot binds decision ID, asset, draft revision, outcome, reason
and decision time to prevent stale projection. Output is allowlisted and omits
reviewer/authorization identity, request/intake IDs, submitted metadata and
outputs, URLs, paths and credentials. The approved next action explicitly
states that no automatic publication occurred.

Appeal requests require the authenticated exact owner and an exact Rejected
decision binding using only owner-visible fields. The statement is untrusted,
trimmed NFC plain text, limited to 1,000 characters and redacted from diagnostics.
Unknown reasons, Approved decisions, stale bindings and conflicting replay fail
closed. The immutable receipt starts Pending and cannot author a reviewer,
resolution, decision mutation, visibility change or delivery authority.

Appeal resolution requires a trusted human reviewer distinct from the original
decision reviewer. Stored resolution binds reviewer kind/authorization revision,
exact appeal and original-decision IDs, asset/revision and timestamps. Automated,
untrusted or same-reviewer attempts and unknown outcome/reason pairs fail closed.
Upheld, Overturned and NeedsMoreInformation are immutable audit facts only;
none mutates the original decision, visibility or delivery authority.

Appeal-result projection is restricted to the authenticated exact owner and
binds authorization to resolution ID, asset, revision, outcome, reason and time.
Only an allowlisted owner-facing tuple is returned. Reviewer/authorization data,
appeal/request/decision IDs, owner statement, outputs, metadata, paths, URLs and
credentials are excluded. Overturned means awaiting a separate trusted action,
not approval, visibility change or delivery authority.

Private Soundboard draft writes require the authenticated exact owner and exact
optimistic revision. Each draft remains Private and contains only one to 64
unique opaque SoundClip references with canonical contiguous order. Bounded
trimmed NFC text and copied item inputs prevent ambiguous or mutable retained
state. Client-declared SoundClip type is not evidence: every new mutation must
match a copied server-owned processed-asset snapshot by exact ID, owner, type,
Private/Pending state and revision. The contract has no bytes, paths, URLs,
credentials, playback, sharing, publication, social counters or delivery
authority.

Soundboard archive/restore requires the authenticated exact owner, exact target
and optimistic revision, a unique request ID and forward UTC time. Archived
drafts are unavailable for edit/detail projection, but their item references
remain unchanged. The lifecycle cannot delete media, invoke retention work or
grant playback/publication authority.

The private Soundboard owner index is bounded to 100 validated drafts, requires
one authenticated exact owner, rejects duplicate IDs and snapshots mutable
input before deterministic sorting. It exposes no descriptions, items, asset
revisions, media evidence, outputs or playback/delivery authority.

Private Soundboard detail reads bind an exact-owner authorization decision to
the collection ID and revision. Current server-owned asset snapshots are copied
and revalidated; changed or missing assets become unavailable, while duplicate
or unrelated evidence fails closed. The projection omits owner IDs, revisions,
moderation details, outputs, paths, URLs, credentials, reasons and playback
authority.

Uploads use scoped signed URLs into non-public quarantine. Extension, detected
MIME, magic bytes, size/duration, malware scan and bounded decoder/transcoder
validation are independent gates. PostgreSQL stores metadata, never raw media.
Workers have resource/time/output limits and cannot publish directly without a
valid moderation transition.

Public UGC requires report, copyright/takedown/counter-notice, strike, banned
hash and audit models. Three strikes do not auto-ban in the MVP. Camera frames
remain local by default; every camera provider has explicit input/output,
cancellation and disposal. Snap research stays in an isolated Web host and off
without review and deployment-provided credentials.

## Residual risks and limitations

- Raw Input does not suppress a key; the foreground application can react to it.
- Software with the same Windows user rights can inspect memory or modify local files; OS account security remains essential.
- Device fingerprints without a serial are best effort.
- A fixed chord observed through Raw Input cannot provide kernel-level recovery if the user session or Agent is hung.
- Launching a user-selected executable inherently grants that executable the user's rights; Phase 1 constrains the slice to an explicit Notepad binding.

Security-sensitive changes require focused tests and an ADR. Do not test hooks, Drivers, elevation, or certificate installation on the user's system without a new explicit instruction.
