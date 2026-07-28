# Authentication architecture

## Status

Community Phase A includes an inert `KeyDeckStudio.Identity` contract boundary,
and Phase 2D begins with a separate disabled
`KeyDeckStudio.Community.Api` composition root. Its versioned account,
external-identity, creator-profile, session, and hashed refresh-token records
validate untrusted values without issuing credentials. The executable maps only
detail-free liveness and fail-closed readiness health routes. No account,
authorization, callback, token, provider, database, migration or
secret-resolution endpoint exists. `AccountsEnabled` remains false and the
App/Agent reference neither server project.

The second inert slice adds S256-only PKCE and authorization-code contracts.
Only hashes or derived challenges cross its boundary: no code, verifier, state,
nonce, or provider token is generated or stored. The pure state transition binds
an authorization code to exact loopback-IP redirect text, a short lifetime and
one successful consume. Persistence must implement the atomic-consume and
token-family-revocation interfaces; the only in-memory implementations are test
fakes. The disabled executable composition root does not map these contracts.

The third inert slice adds account-linking and session-lifecycle policies.
Identity linking uses an exact verified issuer/subject pair and exposes no email
merge input. Link and unlink require authentication no older than ten minutes;
unlink cannot remove the final usable identity. Logout revokes one family,
logout-all increments a monotonic account security version and revokes distinct
families, and refresh rotation accepts only a fresh hashed successor in the same
session/family. These remain pure state transitions without persistence.

The fourth inert slice defines `IIdentityWorkflowRepository` as the single
atomic use-case boundary for create/link, unlink, authorization-code consume,
refresh rotation, logout, logout-all and family revocation. Its bounded read
surface covers accounts, exact issuer/subject links, sessions and token
families. A thread-safe implementation exists only in tests; concurrent tests
prove unique identity ownership and one refresh-rotation winner, while injected
failure and cancellation leave no partial account, link or token state.

The fifth inert slice adds a pure `IdentityStartupGate`. Every capability is
independently false in `IdentityCapabilityConfiguration.Disabled`. Readiness
requires the account flag, a repository health result, token issuance, opaque
signing/provider references, provider and callback flags, a non-loopback HTTPS
public origin, and an explicitly current schema. The evaluator only returns
blocked reasons; it cannot resolve references, start hosting or enable the
Core/App feature default.

The sixth inert slice defines transport-neutral request/result contracts for
authorization start, verified-provider callback completion, code redemption,
refresh, logout and logout-all. Every request has a version, unique request and
cancellation reference, UTC creation time and a deadline of at most two minutes.
Validation binds exact loopback redirects, requires independent state/nonce
proofs and accepts hashes/derived challenges rather than plaintext credentials.
Public errors are deliberately generic. No Identity HTTP route or handler
exists.

The seventh inert slice adds deterministic fixed-window abuse budgets with an
atomic consumption boundary and an atomic replay/idempotency boundary.
Authorization start, callback, redemption and refresh have separate stricter
budgets than logout operations. Replay state
uses a request ID plus a bounded hashed fingerprint, rejects mismatched reuse,
and permits only one concurrent registration winner. Retry responses remain
generic and expose neither account state nor internal client keys. The only
thread-safe limiter and replay implementations are test-local; no middleware,
address store, distributed limiter or production persistence exists.

The eighth inert slice adds an internal request-admission pipeline. It checks
cancellation and startup readiness, validates the typed request, constructs
replay and per-operation abuse inputs, then performs one combined atomic
admission. Startup or request rejection performs no admission write; rate-limit
rejection creates no replay entry; an accepted request consumes both protections
exactly once. Internal stop reasons are mapped to generic public errors and
redacted diagnostics. No request handler or executable endpoint is present.

The ninth inert slice adds a bounded completion lease to accepted admission.
Success completes replay only after the future caller reports its atomic domain
commit; terminal failure also completes replay without claiming success;
retryable failure releases replay for another admission while retaining the
consumed abuse permit. Duplicate outcomes are idempotent, conflicting outcomes
fail closed, and expired or mismatched leases do not mutate state. Structured
audit metadata contains no request body, credential, fingerprint or client key.
Only the test admission lifecycle implements these transitions.

The first Phase 2D executable slice adds a separate health-only Community API.
Its strict versioned configuration loader accepts only non-secret capability
intent, opaque protected-reference IDs and a public HTTPS origin. Unknown or
malformed values fall back to the complete disabled configuration. Repository
readiness and migration currency cannot be supplied by configuration and remain
false, so deployment intent alone cannot make readiness succeed. No reference
is resolved and no Identity route is mapped.

The next Phase 2D slice composes configuration with separate non-secret runtime
evidence. Evidence is valid for at most five minutes, uses UTC and must bind
resolved status to the exact configured opaque references. Stale, future,
overlong, mismatched or version-invalid evidence returns the complete disabled
configuration. The executable supplies only immutable unavailable evidence; no
dependency probe or protected-value resolver exists.

The following Phase 2D slice adds one asynchronous runtime-evidence source
contract behind a maximum five-second reader. Timeout cancels the source and
returns unavailable evidence; caller cancellation propagates. Production uses a
stateless null source exactly once during startup with a one-second bound. It
performs no I/O or background polling.

The disabled host also validates its complete endpoint manifest before
listening. Exactly `GET /health/live` and `GET /health/ready` are permitted.
Missing, duplicate, dynamic, extra, multi-method or mutating routes fail
startup, so no Identity route can appear without an explicit policy change.

All current responses pass through one deterministic hardening middleware.
Caching, sniffing, framing, referrers, cross-origin resource sharing and unused
browser device capabilities are disabled. Unknown paths and unsupported methods
share one bounded generic 404 response without an `Allow` or server-brand
header; `HEAD` returns no body.

The health-only Kestrel transport uses fixed code-owned limits: zero body-read
allowance, 32 headers, 16 KiB aggregate header bytes, an 8 KiB request line,
five-second header receipt, thirty-second keep-alive, 128 connections and no
upgrades. Framed request bodies are rejected generically before endpoint
execution and are never read.

The disabled executable accepts only a versioned port and binds one code-backed
IPv4-loopback HTTP/1 listener. Address/URL settings are rejected, malformed
listener configuration fails startup and `ASPNETCORE_URLS` cannot add a
wildcard listener. Remote TLS/proxy trust remains unimplemented.

`GET /v1/capabilities` is the first versioned non-health route. Its immutable
document hard-codes Accounts, Google sign-in, email sign-in and Creator Profiles
to false. It exposes no startup reasons, dependency state, provider metadata,
account state or reference. App and Agent do not consume it.

The separate `KeyDeckStudio.Community.Persistence` project defines only the
provider-neutral relational metadata for accounts, exact external identities,
sessions, hashed refresh tokens and hashed one-time authorization codes. Values
crossing trust boundaries have explicit lengths and unique lookup indexes;
every mutable row has an optimistic revision and relationships never cascade
delete. No plaintext credential column, connection, seed, repository
implementation or runtime registration exists.

The persistence project pins stable Npgsql EF Core 10.0.3 and contains one
generated PostgreSQL initial migration plus its snapshot. Its design-time
factory selects the provider without a connection string. Offline tests inspect
the generated SQL for the exact five tables, PostgreSQL types, value bounds,
unique security indexes, restricted foreign keys, absence of Identity seed
data/credential material and zero model drift. The migration is not applied.

Future database deployment intent is parsed separately from the relational
model. The only accepted provider name is exact `PostgreSql`, and the
connection is represented solely by an opaque protected reference. Command
timeout is bounded to 1-30 seconds and maximum pool size to 1-100. Unknown,
secret-bearing, runtime-readiness, partial or malformed settings return the
unconfigured default. Production does not load this intent, resolve its
reference or open a connection.

Protected references have a separate unregistered async resolver boundary. A
resolved value is copied into a 1-4096 byte owned buffer that never exposes its
internal array, redacts diagnostics and clears its copy on dispose/finalization.
Resolution has a hard five-second ceiling, propagates caller cancellation,
maps adapter failure to unavailable and disposes secrets returned after timeout.
Production supplies only a stateless unavailable resolver.

An unregistered composition factory can turn those owned bytes into a
configured but unopened Npgsql data source. The payload may contain only one
non-local DNS host, port, bounded database/user names and a password; every
provider/security override is rejected. The factory enforces full TLS
certificate and hostname verification, revocation checking, redacted provider
diagnostics, fixed connection/cancellation bounds and the reviewed command/pool
bounds. Temporary bytes are cleared and provider-owned credential state is
released when the returned handle is disposed. Production neither invokes nor
registers this factory, and no database connection is opened.

A deliberately narrow unregistered EF adapter now implements only the existing
create-or-link command/result behavior. It validates input before context
creation, uses a serializable transaction, revalidates persisted rows, applies
the pure link policy and commits a new account plus exact issuer/subject link
together. Link count and ID uniqueness remain bounded, and server-owned
security/revision values begin at zero. It does not implement the complete
Identity repository, own a retry policy, or appear in API composition.

The existing read-only repository port now has a separate unregistered EF
adapter. Account and issuer/subject lookups are exact and no-tracking. Session
and token-family snapshots fetch at most one row beyond their 64-record bound,
fail closed when oversized, validate every persisted row and return a stable
bounded order. Input validation and cancellation happen before context
creation. No API route consumes these reads.

A narrow unregistered unlink adapter uses a serializable transaction and the
existing pure policy. It loads only the exact account and a capped owned-link
set, revalidates the persisted rows, and removes only an exact owned link after
recent-authentication and final-identity protections pass. Every rejected
decision leaves the database unchanged.

A narrow unregistered refresh-token adapter also uses a serializable
transaction and the existing pure transition. It revalidates the current
hashed record, rejects successor ID/hash collisions, updates the current
successor pointer and optimistic revision, and inserts only the pre-hashed
successor at revision zero. Every non-`Rotated` result performs no write.

The existing authorization-code consumer port now has an unregistered
serializable EF adapter. It looks up only the hashed code, revalidates the row,
delegates exact redirect/PKCE, expiry and one-time decisions to the pure
transition, and increments the optimistic revision only on `Consumed`. It
never receives a plaintext code or verifier.

The token-family revoker port now has an unregistered serializable EF adapter.
It caps and revalidates the matching session/token snapshots, delegates the
revocation timeline to the pure transition and increments revisions only on
rows that actually change. Missing and repeated family revocations are
idempotent no-ops.

Single-session logout has a separate unregistered serializable adapter. It
loads the exact session and capped hashed-token family, composes the existing
pure logout/family transitions and commits only changed revocation timestamps
and revisions. Missing sessions return null and repeated logout is idempotent.

Account-wide logout has a narrow unregistered serializable adapter. It caps and
revalidates every account session and hashed-token family, advances the
monotonic account security version/revision, and composes the pure logout-all
and family transitions. Session/token revisions change only on first
revocation; the account security state advances on each accepted request.

All reviewed relational adapters are now composed behind one unregistered
implementation of the existing `IIdentityWorkflowRepository` port. It only
delegates over a shared context factory; each operation retains its own bounded
transaction and validation. No service-container registration or route uses
the composed repository.

An unregistered async-disposable API composition now owns the hardened unopened
Npgsql handle, context factory and complete repository under one lifetime.
Disposal atomically blocks new contexts and releases provider-owned credential
state; captured repository calls then fail before network access. Diagnostics
remain redacted.

## Components and ownership

- `KeyDeckStudio.Community.Api`: ASP.NET Core Identity backed by PostgreSQL;
  validates external identities and issues KeyDeck sessions.
- Google: external OpenID/OAuth identity provider, not the application's
  permanent session authority.
- Desktop App: OAuth public client using the system browser. It cannot keep a
  client secret.
- Windows Credential Manager or DPAPI: future protected storage for a refresh
  token or opaque credential reference; access tokens remain short-lived and
  preferably memory-only.

## Google sign-in flow

1. Desktop creates high-entropy `state`, nonce, PKCE verifier and S256 challenge.
2. It opens the system browser to a Backend authorization-start endpoint.
3. Backend drives Google authentication and validates issuer, audience,
   signature, nonce, state and provider claims.
4. Backend links or creates `UserAccount` plus `ExternalIdentity` only under an
   explicit account-linking policy.
5. Backend returns a single-use, short-expiry authorization code to an exact
   loopback-IP redirect URI on an ephemeral port.
6. Desktop redeems that code with the PKCE verifier. The Backend atomically
   consumes it and returns a short-lived access token plus rotating refresh
   token.
7. A refresh rotates the token family; reuse revokes the affected family and
   requires reauthentication.

The loopback listener binds only `127.0.0.1`/`::1`, uses an unpredictable path,
opens immediately before authorization, and closes after one bounded response.
No implicit flow, embedded WebView login, permanent Google ID-token session, or
Desktop client secret is allowed.

## Session and account operations

`UserSession` records device/session metadata at the minimum detail needed for
security UX. `RefreshTokenRecord` stores only a keyed hash, family, rotation,
expiry, revocation and reuse-detection metadata. Logout revokes the current
session; logout-all increments a security stamp/revokes every token family.
Account linking requires recent authentication and prevents silent merging by
email alone. Email/password is deferred and requires verified email, modern
password hashing, throttling, recovery and breach-abuse controls.

The disabled email-authentication foundation now accepts only bounded
lowercase-canonical ASCII addresses; internationalized addresses remain
unsupported pending a separate policy. Password bytes remain caller-owned and
disposable across opaque hasher/verifier ports, and no password hash is exposed
to the domain contract. Verification/recovery stores only a bounded one-use
token digest, while delivery-start results are identical for existing and
missing addresses. No email route, sender, password algorithm, store, or
runtime registration exists.

The provider-neutral authenticated-session bootstrap remains internal and
unregistered. It accepts one exact active-account snapshot and material
containing independent opaque IDs plus only a pre-hashed refresh value. Its
atomic writer must create the session and first refresh record together after
rechecking that exact account. Only test fakes exist; no refresh credential is
generated or returned and no persistence adapter, route, registration, or UI
uses this boundary.

An additional owned lease keeps the future raw refresh credential paired with
that pre-hashed material. The coordinator transfers the lease only after the
atomic write succeeds, and the result permits only bounded copying into a
caller-supplied buffer before disposal clears the bytes. Rejection, failure and
cancellation clear the fake credential without transferring it. No production
credential generator or runtime consumer exists.

The existing relational tables now have a narrow unregistered session-bootstrap
writer. A serializable transaction exactly compares the active account,
rejects session/family/record/hash collisions and the 64-session bound, and
inserts the session plus first hashed refresh record together at revision zero.
It adds no model or migration change and is not exposed by repository
composition or any runtime route.

A fake-only token-pair coordinator now prepares a short-lived owned access
token for the exact proposed session before the atomic write, then transfers
both access and refresh credentials only after successful persistence. Both are
copy-only disposable buffers and every failure clears both. No production
issuer adapter, response serializer, route, or runtime registration exists.

An unregistered adapter now bridges the canonical ES256 issuer into that owned
access-token lease after reading an exact account security state. Temporary
UTF-8 bytes are cleared and lease expiry matches the signed lifetime bound.
Only fake security readers and generated signing keys are tested; no runtime
registration or route exists.

The exact account-security-state port now belongs to the Identity boundary and
has a narrow unregistered no-tracking relational reader. Persisted security
versions are revalidated and missing accounts return no state. The reader is
not exposed by the owned repository composition or registered at runtime.

The owned unopened repository composition now exposes that security reader and
the atomic session-bootstrap writer only through internal lifetime-bound seams.
Direct and previously captured access fails before connection creation after
the composition is disposed. Neither seam is registered as a service or route.

The unregistered refresh factory now creates 48-byte CSPRNG credentials and
three independent opaque IDs. Persistence material receives only an
HMAC-SHA256 value under an owned non-exporting 32-byte key handle. Raw
credentials, temporary hashes and key copies are zeroed through disposal, with
finalizers as a last-resort cleanup. No secret reference is resolved at runtime.

One internal unregistered service now owns the complete generated-key
access/refresh bootstrap composition. It binds the CSPRNG refresh factory,
canonical ES256 issuer, exact security-state reader and atomic relational
writer to the repository and key lifetimes. Creation is serialized against
disposal, and both credentials become caller-owned only after persistence
accepts the exact session. The access lease uses the exact expiry emitted by
the canonical signed-token result rather than recomputing it. This service has
no protected-reference resolver, route, runtime registration, response
serialization or UI.

An internal builder can now create that service from two distinct opaque
protected references. It applies the existing bounded resolver independently
to the P-256 signing payload and exact 32-byte refresh HMAC key, immediately
disposes both resolved buffers, and releases the unopened repository plus every
partial handle on failure or cancellation. No reference is configured or
resolved by production startup, and the builder remains unregistered.

A provider-neutral internal completion boundary now accepts only an owned
authenticated account snapshot. It revalidates the exact active account and
authentication instant, delegates one normalized request to the token service,
and always disposes the account lease. Every rejection, malformed or incomplete
output, dependency failure and cleanup failure maps to one generic internal
failure; successful result disposal clears both credentials. No provider or
email flow is connected to this boundary yet.

Two internal adapters now bridge already accepted authentication outcomes into
that owned account lease. Email success requires a generic accepted result and
fresh exact active-account read. External identity success requires an allowed
or already-linked decision with a valid matching account/link snapshot. Every
other state returns no lease, and disposal releases the snapshot.

One internal coordinator now joins those two adapters to the same sign-in
completion boundary. Email and external-identity methods retain separate
validated inputs but share account ownership, session creation, token transfer,
generic failure and cancellation behavior. It remains unreachable at runtime.

Account deletion is a resumable server workflow covering identity, sessions,
profile, private objects, public-content disposition, legal holds, audit
retention and user confirmation. Export produces a bounded, authenticated,
time-limited archive and never includes password hashes, refresh tokens, secrets
or other users' private data.

The disabled export foundation now uses a recently authenticated owner request,
a maximum 24-hour workflow and exact optimistic revisions. Its manifest is an
allowlist of owner-data categories and must explicitly exclude credential
material, token hashes, secrets, internal abuse signals and other users' data.
Cancellation, expiry and completion are pure deterministic transitions; no
archive, path, URL, query or download is produced.

## Cross-workflow account capability matrix

The disabled Phase A capability policy applies one account-status matrix before
future handlers: pre-account authorization needs the Accounts gate but no known
account; profile, linking, disclosure, export and new deletion requests require
an active account; logout remains available to active, suspended and
deletion-pending accounts; only a deletion-pending account may cancel deletion;
deleted accounts authorize nothing. Public Creator Profile reads additionally
require Community. Every internal denial maps to the same generic public
rejection and cannot expose account status.

The disabled contract foundation now models deletion as a revisioned state
machine. An owner request first requires account-wide session revocation; only a
server-owned revocation receipt may advance it to an explicit retention
decision. Legal holds block cleanup, and cancellation is allowed only before
the destructive boundary. These are pure transitions only: no account data is
deleted and no job or endpoint exists.

## API security

Remote requests require HTTPS, explicit timeouts/cancellation, strict redirect
policy, audience/scope checks, rate limits and structured redaction. CSRF applies
to browser/cookie endpoints; bearer APIs require authorization per resource.
Tokens never enter URLs or logs. Server signing keys and Google credentials live
in managed secret storage, not source control.

## References

- OAuth native-app browser, PKCE and loopback guidance: https://datatracker.ietf.org/doc/html/rfc8252
- Google OAuth desktop/PKCE guidance: https://developers.google.com/identity/protocols/oauth2/native-app
- Google OAuth security practices: https://developers.google.com/identity/protocols/oauth2/resources/best-practices
- ASP.NET Core Identity API guidance: https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization
