# Next task

## Latest continuation

Quick Setup now compiles the explicit ordered Notepad-then-text request to the
separately typed Phase 1 `WriteNotepadTextAction`. Protocol v11, Agent
revalidation, additive SQLite persistence and snapshots retain only the exact
reviewed text. The Windows implementation starts built-in argument-free
Notepad, targets a writable UI Automation control only when both it and the
window report the exact new process ID, and closes its owned process on timeout,
cancellation or failure. The target-bound action is forbidden inside sequences
and cannot select an existing or arbitrary application. Complete related suites
pass Core 141/141, Application 178/178, Windows 109/109 and Agent 34/34; the
full x64 Integration suite passes 1039 tests with 3 explicit external cases
skipped, and Release Build exits 0 with 0 errors and 13 known `NU1900`
warnings.

Next, manually verify target independence once on a real selected keyboard:
assign an explicit harmless marker, close Notepad, press the physical key once,
immediately focus another harmless window, and confirm the exact marker appears
once only in the newly opened Notepad. Confirm the other window receives none
of the marker. Do not claim runtime acceptance until this check passes. After
acceptance, review a separately typed allowlist for common local media keys
(volume up/down/mute and play/pause) without arbitrary shortcuts or generated
input sequences.

Quick Setup now compiles one exact Persian/English Notepad-then-text request to
the reviewed Phase 1 `Notepad -> 750 ms delay -> explicit text` sequence. Core,
IPC and Agent independently enforce that exact exception while all other late
text positions remain closed. Focused Core tests pass 9/9, parser/protocol
tests pass 65/65, Agent handler tests pass 26/26, related App tests pass 16/16,
the full x64 Integration suite passes 1038 tests with 3 explicit external cases
skipped, and Release Build exits 0 with 0 errors and 14 known `NU1900`
warnings.

The sequence was manually verified on a real selected keyboard. An explicit
harmless marker was assigned, Notepad was closed, the physical key was pressed
once without changing focus, and one Notepad window received the exact marker
after the reviewed delay. This passed on 2026-08-01. ADR 0224 now supersedes
that shape for newly authored requests without generalizing late text injection.

The App now opens directly on Quick Setup and shows one honest localized
readiness summary for Agent, device confirmation, bounded capture and selected
target state. No work starts automatically. The process smoke verifies the
real default tab, focused WPF binding passes 1/1, readiness/command-state tests
pass 15/15, the full x64 Integration suite passes 1037 tests with 3 explicit
external cases skipped, and Release Build exits 0 with 0 errors and 13 known
`NU1900` warnings.

Next, add one deterministic reviewed multi-step Quick Setup shape for an
explicit request to open Notepad and then insert exact supplied text. Compile
it only to the existing bounded Phase 1 `Sequence` actions with an explicit
reviewed delay, show every step before save and reuse the existing sequence
binding request. Reject missing or invalid text and ambiguous ordering. Add
Persian/English parser, projection, compiler and fake-Agent persistence tests.
Do not generate code, accept shell commands, add visual computer control or
enable either Phase 2 Composer gate.

Quick Setup now reuses the existing Agent-confirmed physical-device selector,
refresh state and bounded key capture on the same page as request review and
save. Pending, failed or disconnected selections still fail closed. The
focused WPF binding test passes 1/1, related command-state tests pass 14/14,
the full x64 Integration suite passes 1036 tests with 3 explicit external cases
skipped, and Release Build exits 0 with 0 errors and 13 known `NU1900`
warnings.

Next, make Quick Setup the default startup tab and add one concise readiness
summary that distinguishes Agent unavailable, no device, selection pending,
ready to capture, capture active and target key selected. Derive it from the
existing state only; do not start hidden work, auto-select a device, auto-save
an action or weaken confirmation. Add localization, projection and startup-view
tests. Do not add a Driver, exclusive input, generated code, visual computer
control or enable either Phase 2 Composer gate.

Quick Setup now converts one explicit Persian or English HTTPS website request
into a typed reviewed Website proposal and persists that exact normalized
address through the existing Phase 1 binding path. Unsafe, credential-bearing,
malformed and multi-URL requests fail closed. Focused parser tests pass 18/18,
related Designer tests pass 14/14, the full x64 Integration suite passes 1036
tests with 3 explicit external cases skipped, and Release Build exits 0 with 0
errors and 14 known `NU1900` warnings.

Next, put the existing physical-keyboard selector directly in Quick Setup so a
new user can choose the device, start bounded capture, press the target key and
author the action without visiting Dashboard or Keyboard Designer. Reuse the
existing `Devices`, `SelectedDevice`, refresh and confirmation state; do not
duplicate device discovery or bypass Agent-confirmed selection. Add WPF binding,
localization and command-state tests. Do not add a Driver, exclusive input,
generated code, visual computer control or enable either Phase 2 Composer gate.

Quick Setup now provides the complete currently supported offline authoring
loop on one page: start bounded key capture, press the target physical key,
write a Persian or English request, review the deterministic proposal and save
it through the existing allowlisted Phase 1 binding path. The focused WPF
binding/localization test passes 1/1, the full x64 Integration suite passes
1035 tests with 3 explicit external cases skipped, and Release Build exits 0
with 0 errors and 14 known `NU1900` warnings.

Next, extend the deterministic Quick Setup parser with one reviewed website
request shape containing an explicit credential-free HTTPS URL. Reuse
`ApprovedWebsitePolicy` and the existing website binding command; never infer,
search for or persist a URL that the user did not provide. Add Persian and
English parser cases, projection tests and an end-to-end fake Agent save test.
Do not add generated code, shell commands, visual computer control, network
requests, a Driver or enable either Phase 2 Composer gate.

Controlled media can now be assigned from either the private library or a
playlist to the physical key selected in Keyboard Designer. The real v10
request persists only the kind/reference, the designer snapshot shows the
saved controlled-media binding, and the UI explicitly labels playback as
pending. Focused Media Library tests pass 6/6, Designer command-state tests
pass 13/13, the full normal Integration suite passes 1035 tests with 3 explicit
external cases skipped, and Release Build exits 0 with 0 errors and 14 known
`NU1900` warnings.

Next, add one composite Agent-side audio/video catalog resolver and register a
configured `ProcessActionLauncher` while the local-media feature remains off by
default. Add an explicit local setting that can enable playback only after a
warning and restart, then run focused process/lifecycle tests. Completion
requires the user to manually verify one imported audio and one imported video
on a real selected keyboard; do not claim playback acceptance before that
hardware/media check.

A fresh user-deliverable Phase 1 x64 bundle is complete. The published folder
contains 58 top-level files with colocated App/Agent executables and .NET 10
runtime manifests; a repository-local ignored ZIP archive and a Persian
quick-start are also available. Publishing exits 0. This is the selected
acceptable local product boundary: it remains unelevated, installs no Driver
or certificate and keeps every incomplete online capability disabled.

Any next product increment needs a user-visible feature choice or a concrete
online deployment topology. Do not infer authority to activate Community
Identity, add routes or serialize credentials from the portable handoff.

Runtime-shutdown audit observation is complete. The first completed shutdown
observation maps stopped, bounded timeout, cancellation or failure to one
value-free `RuntimeShutdown` event, and repeated stop/disposal cannot duplicate
it. Audit unavailability cannot alter the original outcome or abandon retained
disposal. The focused lifetime suite passes 39/39, a broader related
runtime/audit suite passes 157/157, and the full normal Integration rerun passes
1021 tests with 3 explicit external cases skipped. The cumulative normal suite
is 2147 passing tests. Release Build exits 0 with 0 errors and 14 known
`NU1900` warnings.

All internal lifecycle audit points are now selected. Minimal audit still needs
a deployment sink plus retention and access policy. No next prerequisite is
selected. Do not add a production sink, file/database/network write, runtime
registration, route, listener, response serialization or UI without separate
explicit authority.

Callback-completion audit observation is complete. Generic completion status,
cancellation and escaping failure map to value-free `CallbackCompletion`
events without inspecting or changing owned token results. The focused suite
passes 36/36, the related runtime suite passes 121/121, and the full normal
Integration rerun passes 1018 tests with 3 explicit external cases skipped.
The cumulative normal suite is 2144 passing tests. Release Build exits 0 with
0 errors and 26 known `NU1900` warnings.

Minimal audit still needs a deployment sink, retention/access policy and the
shutdown decision. Do not add production wiring, routes, listeners, response
serialization or UI without explicit authority.

Authorization-preparation audit observation is complete. Owned, null,
cancelled and exceptional outcomes map to value-free
`AuthorizationPreparation` events without changing result ownership or the
original outcome when delivery is unavailable. The focused lifetime suite
passes 34/34, the related runtime suite passes 119/119, and the normal
Integration suite passes 1016 tests with 3 explicit external cases skipped.
The cumulative normal suite is 2142 passing tests. Release Build exits 0 with
0 errors and 26 known `NU1900` warnings.

Minimal audit still needs a deployment sink, retention/access policy and
decisions for callback completion and shutdown. Do not add production wiring,
routes, listeners, response serialization or UI without explicit authority.

The selected startup-failure audit observation is complete. After successful
readiness admission, generic closed startup maps to
`RuntimeStartup`/`Rejected`, caller cancellation maps to `Cancelled`, and
other exceptions map to `Failed`. These bounded observations occur after owned
cleanup; unavailable delivery cannot replace the original result or exception.
The focused lifetime suite passes 31/31 and the related runtime suite passes
116/116. The complete normal Integration suite passes 1013 tests with 3
explicit external cases skipped; the cumulative normal suite is 2139 passing
tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings.

Minimal audit still needs a selected deployment sink, retention/access policy
and explicit decisions for authorization preparation, callback completion and
shutdown points. No next prerequisite is selected. Do not add a production
sink, file/database/network write, runtime registration, route, listener,
response serialization or UI without separate explicit authority.

The selected accepted-startup audit compensation is complete. After owned
runtime construction succeeds, the gate returns a started result only when
one value-free `RuntimeStartup`/`Accepted` event is delivered. Unavailable
delivery immediately disposes the constructed host and permanently closes the
gate. The focused lifetime suite passes 28/28 and the related runtime suite
passes 113/113. The complete normal Integration suite passes 1010 tests with 3
explicit external cases skipped; the cumulative normal suite is 2136 passing
tests. Release Build exits 0 with 0 errors and 27 known `NU1900`
audit-endpoint warnings.

Minimal audit still needs a selected deployment sink, retention/access policy
and explicit decisions for startup failure, preparation, callback and shutdown
points. No next prerequisite is selected. Do not add a production sink,
file/database/network write, runtime registration, route, listener, response
serialization or UI without separate explicit authority.

The selected fail-closed readiness-audit integration is complete. Exact
four-reference readiness can reach runtime construction only after one
value-free `ReadinessAdmission`/`Accepted` event is delivered under the bounded
writer policy. Unavailable delivery closes the host before either handler
factory method is called. The focused lifetime suite passes 27/27 and the
related runtime suite passes 112/112. The complete normal Integration suite
passes 1009 tests with 3 explicit external cases skipped; the cumulative normal
suite is 2135 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings.

Minimal audit still needs a selected deployment sink, retention/access policy
and explicit decisions for remaining startup, preparation, callback and
shutdown points. No next prerequisite is selected. Do not add a production
sink, file/database/network write, runtime registration, route, listener,
response serialization or UI without separate explicit authority.

The selected value-free minimal-audit envelope is complete. Its version-one
event contains only normalized category/outcome and UTC occurrence time, with
no identifier or correlation. The unregistered writer enforces five-minute
freshness, a 500 ms sink bound, no retry/buffering and one generic unavailable
result. The focused suite passes 13/13 and the related runtime suite passes
110/110. The complete normal Integration suite passes 1007 tests with 3
explicit external cases skipped; the cumulative normal suite is 2133 passing
tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings.

Minimal audit still needs a selected deployment sink, retention/access policy
and explicit pre-/post-transition integration behavior. No next prerequisite
is selected. Do not add a production sink, file/database/network write,
runtime registration, route, listener, response serialization or UI without
separate explicit authority.

The selected readiness-to-startup ownership gate is complete. One internal
unregistered owner now performs exactly one serialized evidence read, admits
only fresh exact four-reference repository/current-migration evidence and
prevents any handler/runtime construction when evidence is blocked, fails or
races shutdown. The focused lifetime suite passes 25/25 and the related runtime
suite passes 97/97. The complete normal Integration suite passes 994 tests with
3 explicit external cases skipped; the cumulative normal suite is 2120 passing
tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings.

The internal readiness/startup chain is complete but unregistered. Deployment
still requires explicit choices for the offline migration runner, DDL role,
read-only PostgreSQL schema-probe adapter and target-topology acceptance. No
next prerequisite is selected. Do not add a real connection, migration
execution, production resolver, runtime registration, `IHostedService`, route,
listener, response serialization or UI without separate explicit authority.

The selected bounded four-reference readiness source is complete. It resolves
the exact provider-registration, PostgreSQL connection, ES256 signing and
refresh-HMAC references concurrently under one total bound, validates typed
payloads, passes the owned connection only to a narrow fake schema-probe port,
clears every temporary value and emits only short-lived non-secret evidence.
Its focused suite passes 13/13 and the related runtime suite passes 92/92. The
complete normal Integration suite passes 989 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2115 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings.

Repository/migration readiness now lacks only deployment decisions and its
concrete adapter: select the offline migration runner, DDL role and read-only
PostgreSQL connection/schema-probe implementation, then run target-topology
acceptance. No next prerequisite is selected. Do not add a real connection,
migration execution, production resolver, runtime registration, route,
listener, response serialization or UI without separate explicit authority.

The selected four-reference readiness-admission increment is complete. One
pure internal policy now accepts only fresh positive repository and exact
migration evidence whose provider-registration, PostgreSQL connection, ES256
signing and refresh-HMAC references exactly match one admitted activation plan.
It resolves no secret and creates no evidence. The focused admission suite
passes 28/28 and the related runtime suite passes 79/79. The complete normal
Integration suite passes 976 tests with 3 explicit external cases skipped; the
cumulative normal suite is 2102 passing tests. Release Build exits 0 with 0
errors and 26 known `NU1900` audit-endpoint warnings.

Repository/migration readiness remains partially blocked. Offline migration is
the selected policy, but no migration runner or DDL role is selected and no
bounded source yet proves the exact schema plus all four references. Choose
exactly one remaining decision before implementation. Do not add migration
execution, a real connection, protected-value resolution, runtime registration,
route, listener, response serialization or UI without separate explicit
authority.

The selected internal host-lifecycle policy is complete. One unregistered owner
now applies fail-closed startup, forwards preparation/callback work only through
the owned lifetime, closes admission on stop and observes the single retained
disposal task for at most 15 seconds. Timeout and caller cancellation never
cancel or abandon disposal. The focused lifetime suite passes 20/20 and the
related runtime suite passes 67/67. The complete normal Integration suite
passes 964 tests with 3 explicit external cases skipped; the cumulative normal
suite is 2090 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings.

The internal runtime startup/shutdown policy is defined, but actual host
registration and deployment shutdown acceptance remain blocked. No next
prerequisite is selected. Choose exactly one remaining blocked row from
`docs/GOOGLE_AUTHENTICATED_RUNTIME_ACTIVATION_REVIEW.md`; do not add
`IHostedService`, dependency-injection registration, route, listener, response
serialization, production credential, real-network acceptance or UI without
separate explicit authority.

The selected runtime shutdown-ordering increment is complete. The internal
one-shot lifetime now closes admission idempotently before waiting for an
active startup, preparation or callback operation, rejects all later work with
the existing generic results and retains uncancelled exact disposal ownership.
The focused lifetime suite passes 15/15 and the related runtime suite passes
62/62. The complete normal Integration suite passes 959 tests with 3 explicit
external cases skipped; the cumulative normal suite is 2085 passing tests.
Release Build exits 0 with 0 errors and 26 known `NU1900` audit-endpoint
warnings.

Runtime startup/shutdown remains only partially defined. No concrete host
lifecycle adapter, startup failure policy or maximum drain time is selected.
Choose exactly one remaining decision before further implementation; add no
`IHostedService`, dependency-injection registration, route, listener, response
serialization, production credential, real-network acceptance or UI without
separate explicit authority.

The selected fixed-endpoint HTTP handler prerequisite is complete. The new
internal unregistered factory creates distinct token and JWKS handlers with an
exact no-proxy/no-redirect policy, TLS 1.2/1.3, online certificate revocation,
platform certificate validation and bounded connection, pooling, header and
drain behavior. Four fake-only focused tests and the 60-test related runtime
suite pass. The complete normal Integration suite passes 957 tests with 3
explicit external cases skipped; the cumulative normal suite is 2083 passing
tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings.

Google runtime activation remains blocked. No next prerequisite is selected;
choose exactly one remaining blocked row from
`docs/GOOGLE_AUTHENTICATED_RUNTIME_ACTIVATION_REVIEW.md` before implementation.
Do not infer route, runtime-registration, response-serialization, listener,
production-secret, real-network or UI authority from the handler policy.

The owned unregistered authenticated-token service is complete with 10
generated-key cases. It produces an exact valid ES256 access token and
HMAC-bound raw refresh credential, persists only the hash, owns repository/key
lifetimes, closes failure paths and clears both outputs. The canonical issuance
result now exposes the exact signed expiry without changing its positional
constructor. Restore and Release Build exit 0 with 0 Build errors and 13 known
`NU1900` audit-endpoint warnings. The complete normal Integration suite passes
749 tests with 3 explicit external cases skipped, and the cumulative normal
suite is 1837 passing tests.

The narrow protected-key builder is now complete with 10 generated-payload
cases. It resolves distinct signing and refresh-hash references with the
existing hard bound, composes the owned token service, and disposes every
temporary secret, partial key and unopened repository on failure.
The complete normal Integration suite passes 759 tests with 3 explicit external
cases skipped; the cumulative normal suite is 1847 passing tests. Release Build
exits 0 with 0 errors and 13 known `NU1900` audit-endpoint warnings.

The provider-neutral internal sign-in completion coordinator is complete with
12 fake-only cases. It accepts only a valid active owned account snapshot,
transfers only a complete bounded token pair, maps all failures identically and
cleans the account plus both credentials on every path.
The complete Identity suite passes 675/675 and the cumulative normal suite is
1859 passing tests. Release Build exits 0 with 0 errors and 14 known `NU1900`
audit-endpoint warnings.

The owned account-lease adapters are complete with 15 fake-only cases. Accepted
email results re-read the exact active account; accepted external-identity
results validate the exact matching account/link snapshot. All other states
return no lease and disposal releases the snapshot.
The complete Identity suite passes 690/690 and the cumulative normal suite is
1874 passing tests. Release Build exits 0 with 0 errors and 14 known `NU1900`
audit-endpoint warnings.

The unified email/external sign-in completion coordinator is complete with 11
fake-only cases. Both accepted paths delegate through the same owned
account-to-token boundary and retain identical failure behavior.
The complete Identity suite passes 701/701 and the cumulative normal suite is
1885 passing tests. Release Build exits 0 with 0 errors and 14 known `NU1900`
audit-endpoint warnings.

The higher-level disabled authenticated sign-in composition is complete with 8
generated-key and fake-authentication cases. It serializes the full email or
external completion operation against disposal and owns the token service,
repository, signing key and refresh-hash key through one exact lifetime.
The complete normal Integration suite passes 767 tests with 3 explicit external
cases skipped; the cumulative normal suite is 1893 passing tests. Release Build
exits 0 with 0 errors and 27 known `NU1900` audit-endpoint warnings.

Next, add an internal protected-reference builder for the higher-level sign-in
composition. Reuse the existing bounded distinct-key resolution policy, capture
the repository-backed email reader before ownership transfer, and release the
repository plus every partial key/composition on failure. Keep it unregistered
and use generated protected payloads and fake authentication only; add no route,
runtime registration, response serialization or UI.

That higher-level protected-reference builder is complete with 8
generated-payload and fake-authentication cases. It captures the repository
reader before transfer, reuses the bounded distinct-key policy, returns one
owned sign-in composition, and releases the repository plus every partial
secret, key and composition on failure. The complete normal Integration suite
passes 775 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1901 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings.

Next, add one internal three-reference bootstrap builder that combines the
existing protected connection-reference repository bootstrap with the owned
authenticated sign-in builder. Require distinct connection, signing and
refresh-hash references, preserve the existing independent bounds, and release
every secret, data-source handle, repository and partial composition on failure.
Keep it unregistered and fake-only; add no route, runtime registration, response
serialization or UI.

That three-reference bootstrap is complete with 13 generated-payload and
fake-authentication cases. It validates all inputs before resolution, preserves
independent connection/key bounds, resolves in exact connection-signing-refresh
order and transfers one unopened repository into the owned sign-in composition.
Every staged failure or cancellation releases all partial secrets, handles,
keys, repositories and compositions. The complete normal Integration suite
passes 788 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1914 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings.

Next, add an internal fake-only external sign-in coordinator that accepts a
verified external identity, delegates the existing atomic create-or-link
repository operation, and forwards only an accepted exact result into the owned
authenticated sign-in composition. Preserve generic failure parity and exact
ownership/cancellation; add no Google host wiring, route, runtime registration,
response serialization or UI.

That verified external-identity sign-in coordinator is complete with 13
fake-only cases. It distinguishes existing links before command creation,
re-reads their exact active account, generates independent account/link IDs
only for new identities, and forwards only a fully validated `Allowed` or
`AlreadyLinked` result into the owned sign-in completion port. All other states
are one generic failure and cancellation propagates. The complete normal
Integration suite passes 801 tests with 3 explicit external cases skipped; the
cumulative normal suite is 1927 passing tests. Release Build exits 0 with 0
errors and 26 known `NU1900` audit-endpoint warnings.

Next, compose the owned Google callback flow with this verified
external-identity sign-in coordinator behind one internal fake-only completion
boundary. Only a `Verified` callback result may reach repository create-or-link;
cancelled, failed, malformed and replayed callbacks must remain generic and
token-free. Add no ASP.NET host wiring, route, runtime registration, response
serialization or UI.

That owned callback-to-sign-in composition is complete with 10 fake-only cases.
One gate covers callback verification, atomic create-or-link, token completion
and disposal. Only a well-formed `Verified` result advances; cancelled, failed,
malformed, replayed and exceptional callback results remain generic and
token-free. Both callback and sign-in lifetimes are released exactly, including
exceptional callback disposal. The complete normal Integration suite passes
811 tests with 3 explicit external cases skipped; the cumulative normal suite
is 1937 passing tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings.

Next, extend this owned composition with an internal decoded-query completion
entry that reuses the existing server-owned callback correlation and strict
query parser. Preserve borrowed correlation-reference ownership, generic
failure/replay behavior and the same operation/disposal gate. Add no ASP.NET
host wiring, route, runtime registration, response serialization or UI.

That decoded-query authenticated sign-in entry is complete with 5 additional
fake-only cases, bringing the focused owned composition suite to 15. It
delegates correlation resolution and strict parsing to the existing callback
flow under the same operation/disposal gate. The correlation reference remains
borrowed and undisposed; closed results, replay and dependency failures remain
generic and token-free. The complete normal Integration suite passes 816 tests
with 3 explicit external cases skipped; the cumulative normal suite is 1942
passing tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings.

That internal framework-neutral authenticated callback request adapter is
complete with 4 fake-only cases. It shares the existing exact outer-bound
policy with the browser-metadata adapter, forwards bounded decoded input to the
authenticated sign-in entry, transfers the owned result unchanged and preserves
borrowed correlation ownership, generic failure and cancellation behavior. All
24 focused adapter/composition cases pass. The complete normal Integration
suite passes 820 tests with 3 explicit external cases skipped; the cumulative
normal suite is 1946 passing tests. Release Build exits 0 with 0 errors and 27
known `NU1900` audit-endpoint warnings.

That internal owned authenticated callback request composition is complete with
7 fake-only cases. One operation gate combines bounded request adaptation with
the owned Google callback-to-sign-in lifetime, clears retained references before
release, waits for active completion and stays closed after disposal failure.
Owned results transfer unchanged and correlation references remain borrowed.
All 26 focused adapter/composition cases pass. The complete normal Integration
suite passes 827 tests with 3 explicit external cases skipped; the cumulative
normal suite is 1953 passing tests. Release Build exits 0 with 0 errors and 26
known `NU1900` audit-endpoint warnings.

That internal protected-reference bootstrap for the final owned authenticated
Google callback request composition is complete with 7 generated-payload and
fake-callback cases. It accepts ownership of the callback flow, reuses the
three-reference authenticated sign-in bootstrap, carries only its
lifetime-bound borrowed repository port into create-or-link construction and
releases every partial resource on failure, exception or cancellation. All 27
focused bootstrap/composition cases pass. The complete normal Integration suite
passes 834 tests with 3 explicit external cases skipped; the cumulative normal
suite is 1960 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings.

That internal four-reference builder is complete with 9 generated-key and
fake-HTTP cases. It validates distinct registration, connection, signing and
refresh-hash references, constructs the owned callback flow over two owned fake
handlers and delegates to the final request bootstrap. Independent timeout
bounds remain at their existing boundaries, and every handler, callback state,
secret, key and partial sign-in resource is released on failure or cancellation.
All 43 focused builder/bootstrap/exchange cases pass. The complete normal
Integration suite passes 843 tests with 3 explicit external cases skipped; the
cumulative normal suite is 1969 passing tests. Release Build exits 0 with 0
errors and 26 known `NU1900` audit-endpoint warnings.

That internal owned preparation-and-authenticated-callback composition is
complete with 8 fake-flow cases. One shared callback-flow lifetime serves
authorization-attempt preparation and bounded authenticated callback completion
under the same outer gate. Browser and correlation references transfer to the
caller, preparation/completion serialize against each other and disposal, and
exceptional disposal still closes both entries. The four-reference generated-key
case also performs deterministic real preparation over fake HTTP without a
network request. All 32 focused composition/builder cases pass. The complete
normal Integration suite passes 851 tests with 3 explicit external cases
skipped; the cumulative normal suite is 1977 passing tests. Release Build exits
0 with 0 errors and 26 known `NU1900` audit-endpoint warnings.

That internal framework-neutral bounded authorization-preparation request
adapter is complete with 5 fake-only cases. It requires all four inputs and
reuses the existing public HTTPS origin, Google client-ID, explicit-port HTTP
loopback redirect and current-version S256 PKCE policies before delegation.
Invalid input and dependency failure are one generic missing result,
cancellation propagates and the browser correlation reference remains
caller-owned. All 24 focused adapter/preparer/composition cases pass. The
complete normal Integration suite passes 856 tests with 3 explicit external
cases skipped; the cumulative normal suite is 1982 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings.

The bounded preparation adapter is now integrated into the final owned
preparation-and-authenticated-callback composition. Both construction paths
retain the adapter over the same borrowed flow, so every builder-created
preparation call is bounded by construction under the existing shared
operation/disposal gate. Invalid input never reaches the flow, dependency
failure is generically missing, cancellation propagates and browser-reference
ownership still transfers unchanged. The composition suite passes 10/10 cases
and all 24 focused adapter/composition/builder cases pass. The complete normal
Integration suite passes 858 tests with 3 explicit external cases skipped; the
cumulative normal suite is 1984 passing tests. Release Build exits 0 with 0
errors and 26 known `NU1900` audit-endpoint warnings.

The internal closure audit of the unregistered Google
preparation-to-authenticated-callback foundation is complete. One generated-key,
fake-HTTP builder regression prepares a real attempt, completes provider denial
and replays the same correlation through the same final composition. Both
outcomes are generic and token-free, correlation is single-use, the browser
reference remains owned by the preparation result, both HTTP handlers receive
zero requests and the repository path is never reached. Isolation searches
confirm no production consumer, App/Agent project reference, Google UI, route,
runtime registration or authenticated response serialization. The builder
suite passes 10/10 cases. The complete normal Integration suite passes 859
tests with 3 explicit external cases skipped; the cumulative normal suite is
1985 passing tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings. One unrelated local-video tamper case failed once,
then passed 5/5 in isolation and the repeated full suite passed.

ADR 0189 records the first explicit runtime-activation decision. Direct
activation remains rejected because the current host deliberately uses
unavailable readiness, permits only its three disabled routes, listens on HTTP
loopback, and lacks one complete non-secret configuration for the final
builder's four references and independent bounds. Runtime lifetime ownership,
public HTTPS termination, abuse admission and authenticated response shape also
remain undecided. No production code, route, registration, serialization,
listener or UI changed. All 66 focused configuration, readiness,
endpoint-manifest and disabled-host process cases pass. Release Build exits 0
with 0 errors and 26 known `NU1900` audit-endpoint warnings.

The strict non-secret Google authenticated-runtime activation intent is
complete. Its independent version-one section carries four complete
pairwise-distinct protected references and all five required timeout bounds;
absent input is valid and disabled. Unknown, missing, partial, sensitive,
malformed, duplicate or out-of-range settings fail to one disabled result.
Diagnostics redact every reference and timeout, no reference is resolved and no
secret is stored. The public record also revalidates its configured projection.
All 38 focused cases pass. The complete normal Integration suite passes 897
tests with 3 explicit external cases skipped; the cumulative normal suite is
2023 passing tests. Release Build exits 0 with 0 errors and 26 known `NU1900`
audit-endpoint warnings. `Program.cs`, App and Agent do not consume the
contract.

The pure internal activation-admission policy is complete. It aligns all four
identity capability flags, the non-loopback public HTTPS origin, valid
PostgreSQL persistence intent and configured activation intent. Provider,
signing and connection references must match exactly; malformed or mismatched
input returns one singleton disabled plan. Repository and migration readiness
remain separate runtime evidence. Sixteen new cases pass, and combined
intent/admission coverage is 54/54. The complete normal Integration suite
passes 913 tests with 3 explicit external cases skipped; the cumulative normal
suite is 2039 passing tests. Release Build exits 0 with 0 errors and 26 known
`NU1900` audit-endpoint warnings. The policy has no production consumer.

The disabled activation intent now carries every non-secret final-builder value.
Schema version two requires the exact Google client ID plus access-token issuer,
audience and signing-key ID; incomplete unconsumed version one is explicitly
rejected. Existing Google registration and canonical access-token validators
are reused, protected references retain their independent identity-contract
version, and the admissible plan carries exact validated builder values.
Diagnostics redact them. Ten additional cases bring combined intent/admission
coverage to 64/64, and all 75 focused intent/admission/access-token cases pass.
The complete normal Integration suite passes 923 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2049 passing tests. Release Build
exits 0 with 0 errors and 26 known `NU1900` audit-endpoint warnings.

Next, add one internal unregistered plan-to-builder bootstrap that accepts only
an admissible plan plus explicit owned token/JWKS handlers and the existing
narrow resolver, material, time, ID and entropy ports. Delegate exact values to
the final four-reference builder and transfer one owned final composition only
on complete success. A disabled or malformed plan must dispose both handlers
before any resolution; every later failure or cancellation must preserve the
existing exact cleanup. Keep it fake-only and unconsumed by `Program.cs`; add no
route, registration, response serialization, listener change or UI.

That internal plan-to-builder bootstrap is complete with 6 generated-key and
fake-HTTP cases. Disabled or incomplete input releases both explicitly owned
handlers before resolution; admissible input delegates every exact plan value
and transfers only one complete final composition. Later failure and
cancellation preserve the final builder's established cleanup. The three
focused plan/admission/builder suites pass 32/32. The complete normal
Integration suite passes 929 tests with 3 explicit external cases skipped; the
cumulative normal suite is 2055 passing tests. Release Build exits 0 with 0
errors and 26 known `NU1900` audit-endpoint warnings.

Next, add one internal unregistered startup coordinator that loads the existing
non-secret capability, persistence and Google activation configurations,
performs pure admission, and creates owned token/JWKS handlers only after the
plan is admissible. Use an explicit fake handler factory and delegate successful
plans to the existing runtime bootstrap. Disabled or malformed configuration
must create no handler and resolve nothing; partial factory creation, bootstrap
failure and cancellation must release every acquired resource exactly. Keep it
unconsumed by `Program.cs`; add no route, runtime registration, response
serialization, listener change or UI.

That internal startup coordinator is complete with 8 generated-key,
in-memory-configuration and fake-handler cases. It loads the three existing
configuration surfaces and validates admission plus every narrow runtime port
before factory use. Disabled, malformed or incomplete input creates no handler
and resolves nothing. Staged factory failure releases every returned handler,
and successful pairs transfer exactly once to the existing bootstrap. The four
focused configuration/admission/bootstrap/builder suites pass 40/40. The
complete normal Integration suite passes 937 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2063 passing tests. Release Build
exits 0 with 0 errors and 27 known `NU1900` audit-endpoint warnings.

Next, add one internal unregistered one-shot startup lifetime that serializes
concurrent start and disposal around the existing startup coordinator. It may
own at most one successful final composition, must return one generic closed
result after failure or disposal, wait for an active start before releasing the
composition, and prevent duplicate handler creation. Use only in-memory
configuration, generated keys and fake handlers; keep it unconsumed by
`Program.cs` and add no route, runtime registration, response serialization,
listener change or UI.

That internal one-shot startup lifetime is complete with 8 generated-key,
in-memory-configuration and fake-handler cases. One gate serializes concurrent
start and disposal, owns at most one successful composition, clears retained
startup inputs after the first outcome and prevents duplicate handler creation.
Failure or cancellation closes it permanently, while disposal waits for an
active start and releases the final composition exactly once. The five focused
lifetime/startup/admission/bootstrap/builder suites pass 48/48. The complete
normal Integration suite passes 945 tests with 3 explicit external cases
skipped; the cumulative normal suite is 2071 passing tests. Release Build exits
0 with 0 errors and 27 known `NU1900` audit-endpoint warnings.

Next, add one internal unregistered operation facade on the owned startup
lifetime. It may forward preparation and authenticated callback completion only
after successful startup, must hold the same lifetime gate across each active
operation so disposal waits, and must return the existing generic closed
results before startup and after failure/disposal. Keep correlation ownership
borrowed and use only generated keys, fake authentication and fake HTTP; add no
route, runtime registration, response serialization, listener change or UI.

That internal operation facade is complete with 4 additional generated-key and
fake-HTTP cases, bringing the startup lifetime suite to 12/12. Preparation and
authenticated callback completion run only after successful startup and under
the same gate as disposal. Closed states return the existing generic results,
callback correlation remains borrowed, and disposal waits for an active fake
token exchange. The five focused suites pass 52/52. The complete normal
Integration suite passes 949 tests with 3 explicit external cases skipped; the
cumulative normal suite is 2075 passing tests. Release Build exits 0 with 0
errors and 27 known `NU1900` audit-endpoint warnings.

Next, bind authorization preparation to the exact admitted public HTTPS origin
and Google client ID instead of accepting those two values from each operation
caller. Add one narrow internal request carrying only the desktop loopback
redirect and PKCE challenge, retain only the two validated non-secret values
needed after startup, and clear them on failure or disposal. Prove mismatched
caller values can no longer enter the final composition. Keep all work
unregistered and fake-only; add no route, runtime registration, response
serialization, listener change or UI.

Authorization preparation is now bound to the exact admitted public HTTPS
origin and Google client ID. The successful bootstrap result transfers those
two redacted non-secret values with the final composition, and the lifetime
retains only that immutable binding until disposal. Operation callers now
supply only the desktop loopback redirect and PKCE challenge. A post-start
configuration mutation cannot change the generated client ID or callback
origin. The lifetime suite passes 13/13 and the five focused suites pass 53/53.
The complete normal Integration suite passes 950 tests with 3 explicit external
cases skipped; the cumulative normal suite is 2076 passing tests. Release Build
exits 0 with 0 errors and 27 known `NU1900` audit-endpoint warnings.

Next, perform one bounded internal architecture and ownership audit from the
disabled activation-intent loaders through admission, handler creation,
bootstrap, one-shot startup and operation disposal. Confirm every secret,
handler, repository, key, correlation and owned result boundary, and add only
focused regression tests for concrete gaps found. Keep the entire chain
unconsumed by `Program.cs`; add no route, runtime registration, response
serialization, listener change or UI.

That bounded ownership audit is complete. Existing protected-secret,
repository/data-source, signing-key, refresh-hash-key, callback-correlation and
owned-result boundaries remain exact. Two concrete gaps were fixed: aliased
token/JWKS handlers now fail before resolution and dispose once, and
cancellation after token-handler creation now skips JWKS creation and releases
the partial handler. Three regression cases bring the five focused suites to
56/56. The complete normal Integration suite passes 953 tests with 3 explicit
external cases skipped; the cumulative normal suite is 2079 passing tests.
Release Build exits 0 with 0 errors and 27 known `NU1900` audit-endpoint
warnings.

Next, create one documentation-only activation review for the still-disabled
Google authenticated runtime. Enumerate the unresolved production decisions
for a concrete fixed-endpoint handler factory, protected-reference resolver,
repository/migration readiness, host shutdown ownership, callback route and
cookie/response boundary, reverse-proxy HTTPS trust, abuse controls and minimal
audit. Keep activation explicitly blocked and make no runtime registration,
route, listener, response serialization or UI change without a new explicit
implementation decision.

That documentation-only activation review is complete.
`docs/GOOGLE_AUTHENTICATED_RUNTIME_ACTIVATION_REVIEW.md` records the enforced
disabled state, ten independently blocked decision areas, required evidence,
the ordered activation sequence and explicit non-decisions. ADR 0199 keeps
activation blocked and states that readiness, admission and successful internal
construction grant no route authority. The ADR index now includes 0181-0199.
No production code or behavior changed. ADR-link validation passes, the five
focused suites remain 56/56, and the complete normal Integration suite remains
953 passing tests with 3 explicit external cases skipped. Release Build exits 0
with 0 errors and 27 known `NU1900` audit-endpoint warnings.

No implementation task is selected after this review. The next step requires a
new explicit choice of exactly one blocked prerequisite from the activation
review. Route registration, listener changes, credential serialization and UI
remain out of scope unless separately authorized.

## Current state

Phase 0 and Phase 1 are accepted. The first five staged Phase 2A slices cover
proposals, disabled preview, explicit approval, unregistered SQLite storage and
a pure compiler into existing safe Phase 1 bindings/actions. The first Phase 2B
slice adds controlled local WAV/MP3/WMA import plus the unregistered audio
resource resolver, the second adds controlled MP4/WebM import, and the third
adds one-active cancellable preview preparation without playback. The fourth
adds an opaque-reference video action and completion-aware WPF host behind a
default-disabled gate, and the fifth adds a bounded audio-completion wait while
preserving immediate legacy playback. The sixth adds the inert bounded local
playlist aggregate and optimistic repository contract, and the seventh adds its
unregistered strict additive SQLite adapter. The eighth adds an inert
exact-revision proposal-to-key assignment coordinator and optimistic writer
contract. The latest Build has 0 errors and only `NU1900` warnings from the
unavailable NuGet audit endpoint. The ninth slice adds the unregistered strict
SQLite assignment-draft writer, isolated from live Phase 1 bindings. The tenth
adds strict typed draft reads and explicit Phase 1 versus local-media runtime
compatibility. The eleventh adds an exact-revision, fresh-compilation promotion
coordinator with a closed live-writer seam. The twelfth adds the durable atomic
writer and bounded replay receipts for Phase 1-compatible promotions. End-to-end
repository integration now proves compatible promotion and blocked video
promotion together. The production-disabled workflow facade and its dedicated
false-by-default gate are complete. The additive self-versioned Agent command
is fully bounded and validated while keeping protocol v9; production rejects it
at the disabled gate without repository access. A strict mapper and Agent-owned
service now compose the existing facade only after that gate, with fail-closed
resource resolution and stable closed result codes. A real-process regression
proves the production Agent returns `FEATURE_DISABLED`, performs no workflow
database write, does not log transient intent and remains healthy for protocol
v9 snapshots. The latest full suite has 874 passing tests; the new focused
process test also passes.
The internal App coordinator now builds and submits the exact reviewed proposal
only when both future gates are enabled. The validated preview publishes that
exact proposal and prompt/key changes, replacement generation, invalid output,
cancellation, failure or disposal clear it. Stale submission cancellation,
double-submit suppression, closed failure mapping and transient-state release
have focused passing coverage. An internal approval view model now confirms the
exact current proposal ID once and exposes only bounded closed states. A compact
localized confirmation control binds to it and remains hidden unless both
future gates are explicitly enabled. A real STA WPF audit proves production
collapse, test-host visibility, exact command binding and localization parity.
The final Phase 2A/2B low-resource milestone has 0 Build errors and 894/894
passing tests. Phase 2C was then explicitly approved; its first inert monitor
snapshot/target contract slice is complete with focused passing tests.
The unregistered Windows adapter now maps fresh native topology into those
contracts while hashing raw monitor identity; its 5 focused tests pass.
The inert window-selection contract also rejects PID reuse, hidden/owned/tool/
cloaked candidates and ambiguity without collecting titles; its 11 tests pass.
The unregistered Windows polling adapter rechecks process start time and returns
one ephemeral token without reading titles; its 5 focused tests pass.
The inert placement validator rejects stale topology, missing monitors and
out-of-working-area custom bounds; its 7 focused tests pass.
The unregistered gated Windows placement adapter consumes one token and applies
no-focus physical bounds through a fake-tested native seam; its 8 tests pass.
The inert reviewed multi-monitor browser plan binds one through four distinct
exact targets to normalized credential-free HTTPS destinations and closed
sequential/parallel ordering; its 11 focused tests pass.
The pure safe preview revalidates the exact topology and returns only bounded
alias/friendly-name, normalized destinations and ordering policy; its 3 focused
tests pass.
The disabled path-free browser-launch contract requires an opaque application
reference, separate normalized destination, new-window semantics and a bounded
timeout. Success alone carries an exact PID/start-time receipt; its 16 focused
tests pass and Application builds cleanly.
The unregistered single-step coordinator stays disabled in production, compares
fresh security-relevant topology before launch and placement, and stops on
every closed port failure; its 9 fake-only focused tests pass.
The unregistered Windows launcher stays false-gated, resolves only opaque
Application resources, revalidates supported Chrome/Edge/Firefox executables,
keeps new-window arguments separate and returns only an exact process receipt;
its 12 fake-only focused tests pass.
The Windows discovery/placement registry now supports at most four independent
30-second one-use tokens with expiry, replay rejection and oldest-only eviction;
the new tests and all discovery/placement regressions pass.
The production-disabled whole-plan coordinator requires unique per-step
operation IDs, preserves sequential order/stop semantics and bounds parallel
execution to four with linked failure cancellation; its 6 focused tests and all
9 single-step regressions pass.
The Phase 2C closure audit completed on 2026-07-24: Restore and Build succeeded
with 0 errors and only the known NuGet-audit `NU1900` warnings; all 1003 tests
passed (Core 135, Application 160, Windows 100, Agent 30, Integration 119,
Identity 459). Search confirms no Phase 2C runtime registration and the feature
default remains false.
The user then approved preparation of the real Phase 2C check. A separate
preview-first verifier now exists outside App/Agent. Its real preview found
`chrome.exe` and one active `Generic PnP Monitor`, changed no window and stored
nothing. Automated option parsing and the affected Windows seams have focused
coverage.
The explicit single-monitor execution then exited 0, and the user visually
confirmed that a new Chrome window opened maximized on the active display. The
user has no second monitor; multi-monitor parallel placement therefore remains
unaccepted for lack of hardware, not because of an observed failure.
Phase 2D then began after explicit user approval. A separate health-only
`KeyDeckStudio.Community.Api` now evaluates the disabled Identity startup gate.
Its real-process loopback regression passed: liveness is `200`, readiness is
`503`, account routing is absent, and App/Agent remain unchanged. Configuration,
runtime evidence, bounded reading, the exact endpoint manifest, immutable
false-only capability document, provider-neutral five-table model and strict
unregistered PostgreSQL deployment-intent loader and bounded null
protected-reference resolver and offline PostgreSQL migration are complete. The
unregistered hardened unopened data-source factory, narrow transactional
create/link, unlink, hashed-token rotation, authorization-code consume and
token-family revocation, single-session and account-wide logout adapters,
bounded relational reader, complete repository and owned unopened Npgsql
composition are complete. The current normal suite has 1281 passing tests
(Core 135, Application 160, Windows 100, Agent 30, Integration 397, Identity
459).
An additional explicit real-PostgreSQL acceptance test passed 1/1 on
2026-07-26 against a fresh PostgreSQL 17 container. The migration converged,
all five tables existed, and repository rollback/concurrency semantics held.
The container, data and downloaded image were removed afterward; the explicit
test remains excluded from normal runs.
The observed create-or-link serialization abort now has a three-attempt bounded
retry limited to PostgreSQL `40001`/`40P01`. Focused tests and the repeated real
race pass; other workflows remain unchanged.
Real hardened TLS acceptance also passed on 2026-07-27 against an official
ephemeral Neon deployment. `VerifyFull` validated the certificate chain and
DNS hostname through the production data-source factory; migration,
repository semantics and schema cleanup passed. Connection material was never
persisted. ADR 0115 records why optional provider-dependent revocation checking
is no longer forced while `VerifyFull` remains mandatory.
The unregistered exact schema-readiness probe is also complete. It returns only
current/stale/unavailable, has a five-second maximum bound and passed all 9
focused cases without production registration.
The unregistered short-lived readiness-evidence adapter is complete and passed
all 8 focused cases plus the complete 356-test normal Integration suite.
The unregistered two-reference readiness coordinator is also complete. It
passed all 7 focused cases and the complete 363-test normal Integration suite;
temporary secret buffers are disposed and never enter evidence or persistence.
The unregistered current-user Windows Credential Manager read adapter is
complete. It passed all 8 focused/native cases and the complete 371-test normal
Integration suite without creating or changing a credential.
The unregistered owned repository bootstrap is complete. It passed all 7
focused cases and the complete 378-test normal Integration suite; it returns an
unopened disposable composition after clearing the connection secret.
The explicit real Windows Credential Manager/PostgreSQL acceptance also passed
1/1. Three unique temporary credentials and the remote schema were cleaned; the
latest retry with validated payloads also passed 1/1. The normal Integration
suite is 391/391 with three explicit tests skipped.
Exact P-256 PKCS#8 and strict versioned Google registration validation now gate
the two protected-reference readiness claims; all 20 focused cases pass.
The unregistered non-exporting ES256 signing handle is complete. Its expanded
7-case suite passes. The pure bounded access-token envelope policy and
canonical ES256 compact-token codec are also complete. Their 18 Identity and
11 Integration cases cover exact claims, time boundaries, forgery, different
keys, wrong audience/key ID and stale security versions.
The unregistered issuance-admission coordinator is also complete with 11
focused cases. It admits only a validated active account, exact owned live
session and matching account security state, and bounds token expiry by the
session. Build has 0 errors and only the known `NU1900` warnings. The complete
normal Integration suite passes 420/420 with three explicit external cases
skipped; the current cumulative normal suite is 1322 passing tests.

## Next user-directed task

Phase 2D was explicitly approved. The persistence/readiness foundation,
protected-payload validation, owned ES256 handle, exact access-token envelope,
canonical signed-token codec and issuance admission are complete. The next
pure Google authorization-attempt contract and canonical URI builder is also
complete with 13 focused cases. Build has 0 errors and only the known `NU1900`
warnings. The complete normal Integration suite passes 433/433 with three
explicit external cases skipped; the cumulative normal suite is 1335 passing
tests. The provider-neutral single-use authorization-attempt contract is also
complete with 26 focused cases: only state/nonce hashes and an opaque
attempt-owned transient-secret lease are retained, with fixed-time comparison,
ten-minute expiry and replay rejection. Build has 0 errors and only the known
`NU1900` warnings; the Identity suite passes 503/503 and the current cumulative
normal suite is 1361 passing tests. The unregistered bounded in-memory reference
adapter is also complete with 12 focused cases proving one concurrency winner
and verifier zeroization on take, expiry, pruning and disposal. Build has 0
errors and only the known `NU1900` warnings; the complete normal Integration
suite passes 445/445 with three explicit external cases skipped, and the
cumulative normal suite is 1373 passing tests. The strict Google callback and
token-free verified-identity exchange port are also complete with 23 focused
cases. Build has 0 errors and only the known `NU1900` warnings; the complete
normal Integration suite passes 468/468 with three explicit external cases
skipped, and the cumulative normal suite is 1396 passing tests. The
unregistered callback coordinator is also complete with 11 focused cases:
state hashing, atomic consumption, one-use verifier, error handling, concurrent
replay, cancellation, fake exchange and disposal all pass. Build has 0 errors
and only the known 9 `NU1900` warnings; the complete normal Integration suite
passes 479/479 with three explicit external cases skipped, and the cumulative
normal suite is 1407 passing tests. The strict bounded token-response parser,
token-free exchange coordinator and fake transport/JWKS-verifier seams are now
complete with 20 focused cases. The immutable bounded Google JWKS parser and
local `RS256` signature/claim verifier are also complete with 30 focused cases
using generated fake keys. The next offline boundary is a bounded JWKS
snapshot-cache/refresh policy over a fake source and fake clock, including
expiry, one refresh winner and closed failure behavior. That cache is complete
with 14 focused cases. The next boundary is a fixed-HTTPS bounded Google JWKS
source over an injected fake HTTP handler, with explicit timeout, caller
cancellation, redirect rejection and response-size/content validation. That
source is complete with 31 fake-handler cases. The fixed Google token-endpoint
POST transport is also complete with 24 fake-resolver/fake-handler cases
covering exact form fields, protected client-secret resolution and disposal,
bounded response, timeout, caller cancellation, redirects and final-URI
changes. Restore and Release Build exit 0; Build has 0 errors and 13 `NU1900`
warnings because the NuGet audit endpoint was unavailable. The complete normal
Integration suite passes 598/598 with three explicit external cases skipped.
The owned unregistered Google exchange composition is also complete with 6
generated-key fake-HTTP cases covering the complete verified path, fresh JWKS
reuse, forged signatures, source unavailability, handler ownership, partial
construction and disposal. Release Build exits 0 with 0 errors and 14
`NU1900` audit-endpoint warnings; the complete normal Integration suite passes
604/604 with three explicit external cases skipped. The owned unregistered
Google callback flow is also complete with 6 stored-attempt, wrong-state,
replay, provider-denial, secret-cleanup and disposal cases through generated
keys and fake HTTP. Release Build exits 0 with 0 errors and 14 `NU1900`
audit-endpoint warnings; the complete normal Integration suite passes 610/610
with three explicit external cases skipped. The pure strict Google callback
query parser is also complete with 21 exact code/error, duplicate, unknown,
wrong-case, null, empty, oversized, control, malformed-state and ambiguity
cases. Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint
warnings; the complete normal Integration suite passes 631/631 with three
explicit external cases skipped, and the cumulative normal suite is 1559
passing tests. Short-lived server-owned callback correlation is also complete
with 10 focused cases: a canonical 256-bit browser reference is hashed before
storage, resolves the attempt ID outside query data, and is cleared with its
state and verifier. Release Build exits 0 with 0 errors and 14 `NU1900`
audit-endpoint warnings; the complete normal Integration suite passes 641/641
with three explicit external cases skipped, and the cumulative normal suite is
1569 passing tests. Owned authorization-attempt preparation is also complete
with 13 focused cases. It creates independent CSPRNG state, nonce, provider
PKCE verifier and browser correlation, stores private material atomically, and
returns only the authorization URI plus an owned browser reference. Release
Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings; the complete
normal Integration suite passes 654/654 with three explicit external cases
skipped, and the cumulative normal suite is 1582 passing tests. The pure
framework-neutral callback-cookie policy is also complete with 6 focused cases:
fixed name/path, `Secure`, `HttpOnly`, `SameSite=Lax`, attempt-aligned lifetime,
exact deletion, hostile-metadata rejection, and redacted diagnostics. Release
Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings; the complete
normal Integration suite passes 660/660 with three explicit external cases
skipped, and the cumulative normal suite is 1588 passing tests. The pure
callback browser-response policy is also complete with 6 focused cases: all
outcomes use bounded generic plain text, no-store/no-referrer/nosniff metadata,
no identity/provider detail, and mandatory exact cookie deletion. Release Build
exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings; the complete
normal Integration suite passes 666/666 with three explicit external cases
skipped, and the cumulative normal suite is 1594 passing tests. The strict
framework-neutral callback request adapter is also complete with 5 focused
cases covering exact forwarding, all outer bounds, generic failure,
cancellation, borrowed-secret ownership and diagnostics. Release Build exits 0
with 0 errors and 14 `NU1900` audit-endpoint warnings; the complete normal
Integration suite passes 671/671 with three explicit external cases skipped,
and the cumulative normal suite is 1599 passing tests. The pure host response
writer is also complete with 7 focused cases covering exact mutation order,
every outcome, revalidation, pre-cancellation, sink failures and one cookie
deletion. Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint
warnings; the complete normal Integration suite passes 678/678 with three
explicit external cases skipped, and the cumulative normal suite is 1606
passing tests. The fake-only host callback coordinator is also complete with 5
focused cases covering exact end-to-end order, invalid input, cancellation,
borrowed-secret ownership, sink failure and single deletion. Release Build
exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings; the complete
normal Integration suite passes 683/683 with three explicit external cases
skipped, and the cumulative normal suite is 1611 passing tests. The owned
unregistered authorization host is also complete: generated keys, fake HTTP,
protected registration and a fake response sink prove the full
prepare-to-callback browser path, and disposed use fails explicitly. Release
Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings; the complete
normal Integration suite passes 685/685 with three explicit external cases
skipped, and the cumulative normal suite is 1613 passing tests. Strict
unregistered ASP.NET request-reader and response-sink adapters are now complete
with 13 focused `DefaultHttpContext` cases. They enforce exact HTTPS `GET`
input, one canonical cookie, bounded decoded query, no form/body reads, owned
secret disposal, fixed response headers and exact secure cookie deletion.
Release Build exits 0 with 0 errors and 13 `NU1900` audit-endpoint warnings;
the complete normal Integration suite passes 698/698 with three explicit
external cases skipped, and the cumulative normal suite is 1626 passing tests.
The adapters and owned authorization host are now composed behind one
unregistered `HttpContext` boundary. All 20 focused composition cases pass,
including a generated-key complete callback, generic invalid request and
pre-cancellation with no output. Release Build exits 0 with 0 errors and 14
`NU1900` audit-endpoint warnings; the complete normal Integration suite passes
701/701 with three explicit external cases skipped, and the cumulative normal
suite is 1629 passing tests. The unregistered ASP.NET authorization-start writer
is also complete with 4 focused cases. It revalidates the fixed Google endpoint,
exact HTTPS callback, secure cookie metadata and canonical correlation, writes
one no-store `302`, and always disposes the owned secret. Release Build exits 0
with 0 errors and 14 `NU1900` warnings; the complete normal Integration suite
passes 705/705 with three explicit external cases skipped, and the cumulative
normal suite is 1633 passing tests. Preparation and the start-response writer
are now composed inside the owned unregistered ASP.NET host. All 27 focused
host cases pass, including exact start, closed preparation failure,
cancellation and disposal. Release Build exits 0 with 0 errors and 14 `NU1900`
warnings; the complete normal Integration suite passes 709/709 with three
explicit external cases skipped, and the cumulative normal suite is 1637
passing tests. The disabled Identity start/callback host foundation is now
complete. The final isolation audit confirms every new ASP.NET type is
`internal`, App/Agent and the API composition root have no references, and
`Program.cs` still exposes only liveness, readiness, and disabled capabilities.
No Google or Identity route exists. This is the stable boundary. The next task
requires an explicitly reviewed runtime-activation decision before any route,
registration, or user-visible sign-in work. The pure Guest Mode account
boundary is now also complete: its 23 focused cases prove local automation,
media, playlists and keyboard personalization remain account-free, while every
remote operation requires the Accounts gate, its independent feature gate and
a matching active authenticated account. Release Build has 0 errors; the
Identity suite passes 526/526 and the cumulative normal suite is 1660 passing
tests. Next, define only the disabled email-authentication security contracts:
verified canonical address state, password-hasher/verifier ports, generic
outcomes, recovery-token ownership and abuse-control prerequisites. Do not
implement a password algorithm, store a password, add a migration, expose a
route, or register runtime behavior. Those contracts are now complete with 27
focused cases. Release Build has 0 errors; the complete Identity suite passes
553/553 and the cumulative normal suite is 1687 passing tests. Next, define
pure email credential registration, verification and recovery state
transitions over the existing opaque references and hashed one-use proofs.
Require exact revision/timeline checks and generic closed outcomes. Use fake
ports only; do not implement a password algorithm, sender, persistence,
migration, route, runtime registration, or UI. Those transitions are now
complete with 11 focused cases. Release Build has 0 errors; the Identity suite
passes 564/564 and the cumulative normal suite is 1698 passing tests. Next,
define a narrow atomic repository port for canonical-address lookup,
exact-revision credential writes, and purpose-bound proof consumption, then
prove a thread-safe in-memory test adapter. Store only opaque password
references and proof digests. Do not add EF mappings, migration, production
registration, route, sender, password algorithm, or UI. That atomic repository
boundary is now complete with 9 focused concurrency, rollback and password-
replacement cases.
Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings;
the Identity suite passes 573/573 and the cumulative normal suite is 1707
passing tests. The unregistered email sign-in coordinator is now complete with
13 focused cases. Unknown address, wrong password and every other failure share
one generic public result; successful admission requires a verified credential,
opaque password verification and the exact active account. The owned candidate
is disposed on success, failure and cancellation, without claiming equal
timing. Release Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint
warnings; the Identity suite passes 586/586 and the cumulative normal suite is
1720 passing tests. The atomic account-plus-email registration boundary is now
also complete with 9 focused cases. One account and its unverified credential
commit together, concurrent address races expose the same accepted public
result, injected failure leaves neither object, and the owned password is
disposed on every path. The Identity suite passes 595/595 and the cumulative
normal suite is 1729 passing tests. Release Build exits 0 with 0 errors and 14
`NU1900` audit-endpoint warnings. Owned verification-proof preparation is now
complete with 9 focused cases. Only a canonical digest enters the reservation;
fake delivery success commits it, while every failure rolls it back and
disposes the raw token. The Identity suite passes 604/604 and the cumulative
normal suite is 1738 passing tests. Release Build exits 0 with 0 errors and 14
`NU1900` audit-endpoint warnings. Next, define a bounded
verification-completion coordinator over an owned presented token, fake
hashing, and the atomic credential repository. Require the exact proof ID and
credential revision, dispose the token on every path, and keep public failures
generic. That completion boundary is now complete with 8 focused cases.
Concurrent consumption performs one mutation, exact replay is idempotent, and
wrong-token/stale-revision failures are indistinguishable. The Identity suite
passes 612/612 and the cumulative normal suite is 1746 passing tests. Release
Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. Next,
generalize the owned preparation/completion flow for password recovery while
requiring an already verified address and a replacement opaque password
reference. That recovery flow is now complete with 14 focused cases. Only
verified addresses prepare a purpose-bound digest; completion has one atomic
replacement winner, exact replay is idempotent, and rejected states remain
generic. The Identity suite passes 626/626 and the cumulative normal suite is
1760 passing tests. Release Build exits 0 with 0 errors and 14 `NU1900`
audit-endpoint warnings. Next, define a staged opaque password-credential lease with
fake commit/rollback semantics and use it in registration and recovery so a
failed atomic write cannot orphan a newly created password reference. Do not
implement a password algorithm, EF mapping, migration, route, runtime
registration, session creation, or UI. That staged lease is now complete and is
used by both paths. All 20 affected tests pass, including 4 new owned-recovery
commit/rollback and dual-secret lifecycle cases. The Identity suite passes
630/630 and the cumulative normal suite is 1764 passing tests. Release Build
exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. Next, define a
provider-neutral authenticated-session bootstrap contract over an exact active
account, a new session/family, and pre-hashed refresh metadata. Use fake
sources and an atomic fake writer only. Do not implement a token generator,
password algorithm, EF mapping, migration, route, runtime registration, or UI.
That bootstrap boundary is now complete with 12 focused cases. It validates the
exact active-account snapshot, independent IDs, bounded nested expiry and
pre-hashed refresh metadata; the atomic fake writer creates both records or
neither and concurrent exact replay has one mutation winner. The Identity suite
passes 642/642 and the cumulative normal suite is 1776 passing tests. Release
Build exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. Next,
define an owned refresh-credential bootstrap lease that exposes raw credential
bytes only through a disposable owner, supplies the pre-hashed material, and
commits only after the atomic session write. Use fake-only lease/writer
implementations. Do not add a credential generator implementation, persistence,
migration, route, runtime registration, or UI. That owned lease is complete
with 11 focused cases. Raw refresh bytes transfer only after `Created` or exact
`AlreadyApplied`; every rejected, failed, cancelled or disposed path clears
them. The Identity suite passes 653/653 and the cumulative normal suite is 1787
passing tests. Release Build exits 0 with 0 errors and 14 `NU1900`
audit-endpoint warnings. Next, add a narrow unregistered PostgreSQL
implementation of `IAuthenticatedSessionBootstrapWriter` over the existing
account/session/refresh tables. Require a serializable transaction, exact
active-account snapshot, zero partial writes, exact replay and collision
rejection. Do not add a migration, route, runtime registration or UI.
That unregistered writer is complete with 9 focused relational cases. Its
serializable transaction revalidates the exact active account, rejects
session/family/record/hash collisions and the 64-session bound, and creates
both revision-zero rows or neither. The Integration suite passes 718 tests with
3 explicit external cases skipped; the cumulative normal suite is 1796 passing
tests. Release Build exits 0 with 0 errors and 13 `NU1900` audit-endpoint
warnings. Next, define a fake-only coordinator that composes the owned session
bootstrap with short-lived access-token issuance and preserves exact ownership
and cleanup on every failure. Do not expose a route, register runtime services,
generate production credentials, or add UI. That fake-only token-pair
coordinator is complete with 10 focused cases. It binds the access lease to the
exact proposed account/session, transfers both credentials only after atomic
persistence, and clears both on failure or disposal. The Identity suite passes
663/663 and the cumulative normal suite is 1806 passing tests. Release Build
exits 0 with 0 errors and 14 `NU1900` audit-endpoint warnings. Next, add an
unregistered adapter from the existing canonical
`CommunityAccessTokenIssuanceCoordinator` into the owned access-token lease.
Use generated fake signing keys only and add no route, runtime registration,
response serialization or UI. That owned canonical adapter is complete with 6
generated-key cases. It requires exact account security state, reuses canonical
ES256 admission/signing, copies the compact token into clearable bytes and
preserves the signed/session expiry bound. The Integration suite passes 724
tests with 3 explicit external cases skipped; the cumulative normal suite is
1812 passing tests. Release Build exits 0 with 0 errors and 13 `NU1900`
audit-endpoint warnings. Next, add a narrow unregistered PostgreSQL
account-security-state reader for this adapter. Add no route, runtime
registration, response serialization or UI. That reader is complete with 4
focused relational cases, and all 6 owned-issuer cases still pass. The port
stays in Identity while persistence performs one exact no-tracking validated
read. The Integration suite passes 728 tests with 3 explicit external cases
skipped; the cumulative normal suite is 1816 passing tests. Release Build exits
0 with 0 errors and 13 `NU1900` audit-endpoint warnings. Next, expose the
session-bootstrap writer and account-security-state reader only through the
existing owned, unregistered repository composition. Add no route, runtime
registration, response serialization or UI.
Those internal lifetime-bound seams are complete. The owned repository
composition constructs both adapters over one context factory, and direct or
captured calls after disposal fail before connection creation. All 6
composition cases pass. The Integration suite passes 729 tests with 3 explicit
external cases skipped; the cumulative normal suite is 1817 passing tests.
Release Build exits 0 with 0 errors and 13 `NU1900` audit-endpoint warnings.
Next, define a CSPRNG refresh-credential lease factory over a non-exporting
keyed-hash handle, using generated fake key material only. Add no secret-store
registration, route, response serialization or UI. That factory is complete
with 10 focused cases. It creates 48-byte raw credentials, three independent
opaque IDs and only an HMAC-SHA256 persistence value under a non-exporting
32-byte key handle. Disposal and finalization clear raw/key material. The
Integration suite passes 739 tests with 3 explicit external cases skipped; the
cumulative normal suite is 1827 passing tests. Release Build exits 0 with 0
errors and 13 `NU1900` audit-endpoint warnings. Next, compose the refresh
factory, canonical access issuer, token-pair coordinator and lifetime-bound
repository seams into one owned unregistered service using generated keys only.
Add no protected-reference resolution, route, runtime registration, response
serialization or UI.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0087 record proposal through compiler, local-media, preview,
  gated playback/completion, playlist persistence and inert key assignment
  trust boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 14 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleHttpsTokenEndpointTransport.cs`
  is the unregistered fixed Google code-exchange transport.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleHttpsTokenEndpointTransportTests.cs`
  contains its fake-only security and lifecycle verification.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCodeExchangeComposition.cs`
  owns the complete unregistered token/JWKS/cache/verifier exchange path.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleAuthorizationCodeExchangeCompositionTests.cs`
  proves that path using generated keys and fake HTTP only.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCallbackFlowComposition.cs`
  owns the unregistered stored-attempt-to-verified-identity callback path.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationCallbackQueryParser.cs`
  strictly converts decoded query pairs into the normalized callback while the
  attempt ID remains outside query data.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackCorrelation.cs`
  defines the redacted resolver contract used by the in-memory attempt store.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationAttemptPreparation.cs`
  owns CSPRNG generation, derivation, atomic insertion and browser-reference
  lifetime.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackCookiePolicy.cs`
  defines exact value-free secure write/deletion metadata for a future host.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackBrowserResponsePolicy.cs`
  maps callback completion to generic bounded no-store browser metadata.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackRequestAdapter.cs`
  bounds decoded query and borrowed correlation before invoking the owned flow.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackResponseWriter.cs`
  revalidates and writes exact response metadata to a fake host sink.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleCallbackHostCoordinator.cs`
  joins bounded callback input to exact fake host output.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAuthorizationHostComposition.cs`
  owns the full disabled preparation and callback-host lifetime.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAspNetCallbackAdapters.cs`
  provides strict unregistered ASP.NET request and response boundaries.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleAspNetCallbackAdaptersTests.cs`
  proves exact request bounds, no body access, ownership and response deletion.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAspNetAuthorizationHost.cs`
  owns the unregistered strict `HttpContext` callback composition.
- `src/KeyDeckStudio.Community.Api/CommunityGoogleAspNetAuthorizationStartWriter.cs`
  emits the exact unregistered secure-cookie authorization redirect.
- `tests/KeyDeckStudio.IntegrationTests/CommunityGoogleAspNetAuthorizationStartWriterTests.cs`
  proves redirect, rejection, cancellation and owned-secret disposal.
