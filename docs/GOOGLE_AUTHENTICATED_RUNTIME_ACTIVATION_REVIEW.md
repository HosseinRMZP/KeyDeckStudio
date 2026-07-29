# Google authenticated runtime activation review

Status: **Blocked**

Reviewed: 2026-07-29

This review covers only the disabled Community API Google authenticated runtime
foundation. It is not an activation plan and grants no authority to register a
runtime service, add a route, change the listener, serialize credentials or
expose UI.

## Current enforced state

- `Program.cs` uses `UnavailableCommunityApiRuntimeReadinessSource`, registers
  no identity runtime and maps only the three manifest-approved disabled-host
  `GET` endpoints.
- Kestrel listens on HTTP/1 loopback. It is not a public HTTPS termination
  boundary and no trusted-forwarded-header policy is configured.
- The complete authenticated Google runtime chain is internal, unregistered and
  one-shot. Tests use in-memory configuration, generated keys, fake
  authentication, fake handlers and repository fixtures.
- The internal chain owns handlers, resolved secrets, repository/data-source
  lifetime, signing and refresh-hash keys and the final composition. Callback
  correlation is borrowed during completion, and owned preparation/token
  results transfer to their caller.
- No Driver, App route, Agent route or UI consumes this foundation.

## Blocking decision matrix

| Area | Existing reviewed foundation | Missing production decision and evidence | Status |
| --- | --- | --- | --- |
| Fixed-endpoint HTTP handlers | The internal unregistered factory creates distinct owned token and JWKS handlers. It disables proxy use, redirects, decompression, cookies, ambient credentials and trace propagation; permits only TLS 1.2/1.3; requires online certificate-revocation checks; applies bounded connection/header/drain policies; and leaves certificate validation on the platform default. The transports retain immutable HTTPS destinations. Fake-only tests prove exact policy, distinct ownership and pre-cancellation. | Validate online revocation reachability and direct outbound connectivity in the selected deployment topology. The factory remains unregistered and is not activation authority. | Defined internally; activation blocked |
| Protected-reference resolver | References are opaque, pairwise distinct and resolved through bounded ports. Current-user Windows Credential Manager has a read-only adapter and opt-in acceptance evidence. | Select the Community API process identity and secret store for deployment. Define ACLs, provisioning, rotation, rollback and deletion for provider registration, PostgreSQL connection, ES256 signing and refresh HMAC references. Prove no plaintext secret enters configuration, logs or crash artifacts. | Blocked |
| Repository and migration readiness | ADR 0101 keeps migrations offline. An internal unregistered source resolves all four exact plan references concurrently under one bound, validates provider/signing/refresh payload types, supplies the owned connection value only to a narrow read-only schema-probe port, clears every value and emits short-lived non-secret evidence. Pure admission requires exact binding plus positive repository/current-migration state. A one-shot readiness-gated host owner now prevents handler/runtime construction until that admission succeeds and closes permanently on blocked or failed evidence; stop racing the evidence read also prevents startup. | Select the offline migration runner and DDL role, and implement the connection/schema-probe port for the chosen deployment without schema mutation. Run the real PostgreSQL procedure in that topology and prove schema drift blocks startup. | Defined internally; deployment adapter and acceptance blocked |
| Runtime startup and shutdown | An internal unregistered host lifetime owns fail-closed startup, preparation, callback and stop. Failed startup triggers exact uncancelled cleanup. Stop closes admission, observes drain for at most 15 seconds and returns a generic timeout while retaining the single disposal task through completion. Fake-only tests cover repeated stop, failed start, timeout, observation cancellation and exact handler cleanup. | Select and separately review the actual host registration mechanism and shutdown integration. Prove the deployed host invokes this boundary once, reports but does not abandon a timed-out drain, and waits for final disposal before process teardown. | Defined internally; host integration blocked |
| Authorization-start route | Strict preparation, secure cookie metadata and an unregistered ASP.NET start writer exist. Origin and client ID are bound to admitted startup values. | Select the exact public route, endpoint metadata, request method, anti-cache policy and caller admission. Amend the endpoint manifest explicitly and prove no alternate route can invoke preparation. | Blocked |
| Callback route and browser response | Strict HTTPS `GET` request copying, canonical secure cookie handling, bounded query parsing, mandatory cookie deletion and a generic no-store browser response writer exist. | Select the exact registered callback route and failure behavior under response-started, disconnect and shutdown races. Prove correlation deletion on every admitted terminal path through a real HTTPS deployment boundary. | Blocked |
| Authenticated credential delivery | The internal callback result can own an access token and refresh credential; no response serialization exists. | Decide how the desktop client receives credentials without placing them in URLs, browser bodies, logs or ambient process arguments. Define one-time transfer, client binding, replay behavior and clearable ownership. This decision is required before any successful callback route can be exposed. | Blocked |
| Public HTTPS and reverse proxy trust | Configuration requires a non-loopback public HTTPS origin; the current listener remains HTTP loopback-only. | Select direct TLS versus a named reverse proxy. If proxied, define exact trusted proxy addresses/networks, forwarded-proto/host processing order, host allowlist, path-base policy, HSTS ownership and certificate operations. Prove spoofed forwarded headers cannot satisfy HTTPS/origin checks. | Blocked |
| Abuse protection | Pure fixed-window admission, replay and completion contracts exist without a production adapter. Authorization attempts are bounded and single-use. | Select durable or distributed counters, dimensions, thresholds, lockout privacy, clock source, cleanup and failure mode for authorization start, callback, account linking and token issuance. Prove concurrency and restart behavior without logging identifiers or typed content. | Blocked |
| Minimal audit | A separate internal version-one Google runtime event contains only category, normalized outcome and UTC occurrence time. It has no identifier or correlation field. An unregistered writer accepts events no older than five minutes, applies a maximum 500 ms sink bound, never retries or buffers, propagates caller cancellation and maps sink failure/timeout to one unavailable result. The readiness-gated host requires delivered accepted-readiness and accepted-startup events before continuing, then observes value-free rejected, cancelled or failed startup, authorization preparation, callback completion and exactly one shutdown outcome after their owned transitions. Unavailable post-transition delivery never changes the original outcome or ownership. Reflection and fake-only lifecycle tests prohibit sensitive fields and duplicate shutdown events. | Select the deployment sink, retention and access controls. Prove the chosen backend preserves the existing bounds without retry buffers, identifiers or sensitive correlation. | Internally integrated; deployment sink and policy blocked |
| Deployment acceptance | Fake-only and generated-key automated suites cover the internal chain. Real Credential Manager/PostgreSQL tests remain explicit opt-in cases. | Execute target-topology HTTPS/proxy, secret-store, PostgreSQL, shutdown, replay, rate-limit and credential-delivery acceptance with disposable credentials. Record redacted evidence under repository-local `.artifacts/` only. | Blocked |

## Required activation sequence

Any later activation proposal must be split into independently reviewed steps:

1. select and document one concrete deployment topology and process identity;
2. close handler, resolver, database/migration and host-lifetime decisions
   without adding routes;
3. close HTTPS/proxy, abuse and minimal-audit decisions;
4. select the authenticated credential-delivery protocol;
5. add route/manifest changes only in a separate versioned ADR with exact
   request, response and shutdown tests;
6. run target-topology acceptance before claiming readiness or enabling any
   capability flag.

Failure at any step leaves the current unavailable readiness source, endpoint
manifest and disabled capability document unchanged.

## Explicit non-decisions

This review does not select ASP.NET dependency injection registrations,
`IHostedService`, inbound reverse-proxy software, a cloud secret manager, a database
migration runner, an audit backend, a rate-limit store, a desktop credential
transfer protocol or any public route. It does not authorize production
credentials, real Google traffic or UI work.
