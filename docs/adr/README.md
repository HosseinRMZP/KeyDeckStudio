# Architecture decision records

ADRs are immutable decision history. A changed decision is recorded by adding a new ADR that supersedes an earlier one; do not silently rewrite accepted consequences after implementation.

| ADR | Decision | Status |
|---|---|---|
| [0001](0001-desktop-stack.md) | .NET 10, WPF, MVVM, Generic Host | Accepted |
| [0002](0002-raw-input.md) | Windows Raw Input for device attribution | Accepted |
| [0003](0003-agent-process.md) | per-user Agent process, not a Service | Accepted |
| [0004](0004-exclusive-input-modes.md) | Phase 1 non-exclusive mode; exclusive modes deferred | Accepted |
| [0005](0005-community-pack-security.md) | inert, permissioned, code-free Community packs | Accepted for future Phase 5/6 |
| [0006](0006-ipc.md) | current-user versioned Named Pipe IPC | Accepted |
| [0007](0007-local-persistence.md) | EF Core/SQLite and explicit data-root resolution | Accepted |
| [0008](0008-visual-keyboard-layouts.md) | versioned data-driven keyboard layouts and bounded live state | Accepted |
| [0009](0009-bounded-action-queue.md) | bounded sequential action execution with cancellation | Accepted |
| [0010](0010-physical-keyboard-grouping.md) | group Raw Input interfaces by Windows device container | Accepted |
| [0011](0011-single-binding-per-physical-key.md) | keep one active binding per physical key and clean legacy duplicates | Accepted |
| [0012](0012-creator-profile-vs-automation-profile.md) | separate local automation and social creator profiles | Accepted for future Community phases |
| [0013](0013-authentication-and-google-sign-in.md) | Backend-owned identity and browser Google sign-in with PKCE | Accepted for Community Phase A |
| [0014](0014-media-object-storage.md) | object storage for media bytes; PostgreSQL for metadata | Accepted for Community Phase B |
| [0015](0015-upload-quarantine-pipeline.md) | quarantine and validate every upload before publication | Accepted for Community Phase B |
| [0016](0016-camera-effects-provider-model.md) | provider/session boundary for camera effects | Accepted for future Camera phases |
| [0017](0017-snap-camera-kit-web-research.md) | isolated Camera Kit Web research, disabled by default | Research only |
| [0018](0018-user-generated-content-moderation.md) | moderated, reportable and appealable UGC | Accepted for future public Community phases |
| [0019](0019-atomic-identity-request-admission.md) | atomic replay and rate-limit admission after fail-closed validation | Accepted for disabled Community Phase A |
| [0020](0020-identity-request-completion-lifecycle.md) | bounded idempotent completion after admitted Identity work | Accepted for disabled Community Phase A |
| [0021](0021-additive-creator-profile-aggregate.md) | additive profile assets/counters with atomic username and revision writes | Accepted for disabled Community Phase A |
| [0022](0022-creator-profile-public-projection.md) | gated, revision-bound allowlisted Creator Profile projection | Accepted for disabled Community Phase A |
| [0023](0023-owner-controlled-profile-disclosure.md) | owner-controlled, private-by-default Creator Profile disclosure state | Accepted for disabled Community Phase A |
| [0024](0024-resumable-account-deletion-workflow.md) | revisioned account deletion with session and retention gates | Accepted for disabled Community Phase A |
| [0025](0025-allowlisted-account-data-export.md) | expiring owner export with mandatory exclusion manifest | Accepted for disabled Community Phase A |
| [0026](0026-cross-workflow-account-capabilities.md) | one fail-closed account-status matrix across Phase A workflows | Accepted for disabled Community Phase A |
| [0027](0027-private-media-upload-admission.md) | private owner-only declared media admission using shared taxonomy | Accepted for disabled Community Phase B |
| [0028](0028-atomic-private-upload-reservation.md) | atomic replay-safe owner upload quota reservation | Accepted for disabled Community Phase B |
| [0029](0029-server-owned-quarantine-completion.md) | server-owned idempotent quarantine completion receipt | Accepted for disabled Community Phase B |
| [0030](0030-server-owned-quarantine-inspection.md) | fail-closed server-owned quarantine inspection facts | Accepted for disabled Community Phase B |
| [0031](0031-bounded-server-extracted-media-metadata.md) | bounded type-specific server-extracted media metadata | Accepted for disabled Community Phase B |
| [0032](0032-bounded-media-processing-lease.md) | allowlisted resource-bounded media processing lease | Accepted for disabled Community Phase B |
| [0033](0033-allowlisted-derived-output-manifest.md) | exact allowlisted server-derived output manifest | Accepted for disabled Community Phase B |
| [0034](0034-private-processed-media-asset-draft.md) | private pending owner-bound processed media draft | Accepted for disabled Community Phase B |
| [0035](0035-owner-editable-private-media-metadata.md) | bounded owner-editable private media metadata | Accepted for disabled Community Phase B |
| [0036](0036-private-media-moderation-intake-receipt.md) | immutable exact-snapshot moderation-intake receipt | Accepted for disabled Community Phase B |
| [0037](0037-private-media-moderation-decision.md) | trusted immutable moderation review decision | Accepted for disabled Community Phase B |
| [0038](0038-owner-safe-moderation-result-projection.md) | exact-owner safe moderation result projection | Accepted for disabled Community Phase B |
| [0039](0039-bounded-owner-moderation-appeal.md) | bounded exact-owner Pending moderation appeal | Accepted for disabled Community Phase B |
| [0040](0040-independent-moderation-appeal-resolution.md) | independent trusted human appeal resolution | Accepted for disabled Community Phase B |
| [0041](0041-owner-safe-appeal-result-projection.md) | exact-owner safe appeal-result projection | Accepted for disabled Community Phase B |
| [0042](0042-private-owner-soundboard-draft.md) | private exact-owner ordered Soundboard draft | Accepted for disabled Community Phase C |
| [0043](0043-server-owned-soundclip-eligibility.md) | server-owned exact-revision SoundClip eligibility | Accepted for disabled Community Phase C |
| [0044](0044-owner-safe-soundboard-projection.md) | exact-owner current-availability Soundboard projection | Accepted for disabled Community Phase C |
| [0045](0045-private-soundboard-archive-lifecycle.md) | reversible exact-owner Soundboard archive lifecycle | Accepted for disabled Community Phase C |
| [0046](0046-bounded-owner-soundboard-index.md) | bounded deterministic exact-owner Soundboard index | Accepted for disabled Community Phase C |
| [0047](0047-reviewed-https-website-action.md) | reviewed credential-free HTTPS website action delegated to the default browser | Accepted |
| [0048](0048-local-automation-profile-layer-model.md) | bounded local Automation Profile/Layer model with fail-closed revisioned switching | Accepted for staged local implementation |
| [0049](0049-local-profile-layer-persistence-and-agent-switching.md) | SQLite migration, IPC v9 and Agent-owned local profile/layer switching | Accepted |
| [0050](0050-automation-plan-proposal-boundary.md) | proposal-only local Automation Composer boundary reusing existing parser/actions | Accepted for staged Phase 2A/2B |
| [0051](0051-feature-gated-automation-composer-preview.md) | feature-gated preview UI with cancellation and fail-closed provider validation | Accepted for staged Phase 2A |
| [0052](0052-approved-automation-plan-and-write-contract.md) | raw-prompt-free approved plan and optimistic idempotent repository contract | Accepted for staged Phase 2A |
| [0053](0053-approved-automation-plan-sqlite-storage.md) | additive bounded SQLite storage for approved plans with strict reload validation | Accepted for staged Phase 2A |
| [0054](0054-approved-plan-compiler-boundary.md) | fail-closed approved-plan compiler reusing allowlisted Phase 1 actions | Accepted for staged Phase 2A |
| [0055](0055-controlled-local-audio-catalog.md) | opaque controlled local audio import with signature, size and content-hash validation | Accepted for staged Phase 2B |
| [0056](0056-controlled-local-video-catalog.md) | opaque controlled MP4/WebM import with bounded container and hash validation | Accepted for staged Phase 2B |
| [0057](0057-inert-local-media-preview-preparation.md) | one-active cancellable preview preparation over hash-validated controlled media | Accepted for staged Phase 2B |
| [0058](0058-gated-controlled-video-playback-action.md) | opaque-reference video action with completion-aware WPF host behind a disabled gate | Accepted for staged Phase 2B |
| [0059](0059-bounded-media-completion-wait.md) | bounded audio-session completion wait preserving immediate legacy playback | Accepted for staged Phase 2B |
| [0060](0060-inert-local-media-playlist-aggregate.md) | bounded immutable local playlist with typed opaque references and optimistic replay | Accepted for staged Phase 2B |
| [0061](0061-strict-local-playlist-sqlite-storage.md) | additive strict SQLite playlist snapshots with transactional optimistic mutation | Accepted for staged Phase 2B |
| [0062](0062-inert-approved-plan-key-assignment.md) | revalidated approved-plan compilation into idempotent optimistic inert binding writes | Accepted for staged Phase 2B |
| [0063](0063-strict-automation-plan-binding-draft-storage.md) | transactional strict binding drafts kept separate from live Phase 1 bindings | Accepted for staged Phase 2B |
| [0064](0064-inert-binding-draft-read-and-compatibility.md) | strict inert draft projection and explicit Phase 1/media-runtime compatibility | Accepted for staged Phase 2B |
| [0065](0065-gated-compatible-binding-promotion.md) | exact-revision recompilation and gated promotion of Phase 1-compatible drafts | Accepted for staged Phase 2B |
| [0066](0066-durable-phase1-compatible-live-binding-writer.md) | atomic live binding plus bounded durable promotion receipt for compatible drafts | Accepted for staged Phase 2B |
| [0067](0067-production-disabled-local-automation-workflow.md) | ordered explicit approval-to-assignment facade with production wiring disabled | Accepted for staged Phase 2B |
| [0068](0068-self-versioned-local-workflow-agent-command.md) | bounded self-versioned workflow command on compatible IPC v9 with fail-closed Agent gate | Accepted for staged Phase 2B |
| [0069](0069-gated-agent-local-workflow-service.md) | strict contract mapping and Agent-owned workflow composition after the disabled gate | Accepted for staged Phase 2B |
| [0070](0070-disabled-app-workflow-submission-coordinator.md) | exact reviewed-proposal App submission lifecycle behind two disabled gates | Accepted for staged Phase 2B |
| [0071](0071-preview-submission-lifecycle-wiring.md) | current validated preview exclusively owns transient submission state | Accepted for staged Phase 2B |
| [0072](0072-disabled-explicit-workflow-approval-model.md) | exact-ID approval interaction with bounded closed submission state | Accepted for staged Phase 2B |
| [0073](0073-double-gated-composer-approval-control.md) | localized exact-ID approval control hidden behind both future gates | Accepted for staged Phase 2B |
| [0074](0074-app-level-hidden-approval-binding-audit.md) | STA WPF audit of production collapse, enabled binding and localization parity | Accepted for staged Phase 2B |
| [0075](0075-inert-exact-monitor-target-contracts.md) | bounded opaque monitor snapshots and fail-closed exact target resolution | Accepted for staged Phase 2C |
| [0076](0076-unregistered-windows-monitor-discovery.md) | fresh bounded Win32 topology mapping with hashed raw monitor identity | Accepted for staged Phase 2C |
| [0077](0077-inert-exact-launched-window-selection.md) | bounded exact launched-process window selection without titles or fallback | Accepted for staged Phase 2C |
| [0078](0078-unregistered-bounded-windows-window-discovery.md) | cancellable bounded title-free Win32 polling with ephemeral handle tokens | Accepted for staged Phase 2C |
| [0079](0079-inert-exact-window-placement-validation.md) | exact reviewed-topology placement modes and bounded physical-pixel geometry | Accepted for staged Phase 2C |
| [0080](0080-production-disabled-one-use-window-placement.md) | gated one-use no-focus Win32 placement with closed native failures | Accepted for staged Phase 2C |
| [0089](0089-disabled-community-api-health-host.md) | separate detail-free health-only host with every Identity capability disabled | Accepted for Phase 2D disabled foundation |
| [0090](0090-strict-non-secret-community-api-configuration.md) | strict non-secret deployment intent with runtime readiness kept unconfigurable | Accepted for Phase 2D disabled foundation |
| [0091](0091-expiring-runtime-bound-community-readiness.md) | fresh exact runtime evidence composed separately from deployment intent | Accepted for Phase 2D disabled foundation |
| [0092](0092-bounded-null-community-readiness-source.md) | one bounded cancellation-aware startup read from a production null source | Accepted for Phase 2D disabled foundation |
| [0093](0093-exact-disabled-community-endpoint-manifest.md) | exact startup allowlist of the two read-only health routes | Accepted for Phase 2D disabled foundation |
| [0094](0094-generic-hardened-community-health-responses.md) | deterministic security headers and generic body-free HEAD/not-found behavior | Accepted for Phase 2D disabled foundation |
| [0095](0095-bounded-health-only-kestrel-transport.md) | fixed no-body, header, timeout and connection limits for the disabled host | Accepted for Phase 2D disabled foundation |
| [0096](0096-strict-ipv4-loopback-community-listener.md) | one versioned port on code-backed IPv4 loopback despite URL overrides | Accepted for Phase 2D disabled foundation |
| [0097](0097-false-only-public-community-capabilities.md) | immutable versioned false-only account capability discovery | Accepted for Phase 2D disabled foundation |
| [0098](0098-provider-neutral-community-identity-model.md) | five-table provider-neutral Identity relational metadata without migration | Accepted for Phase 2D disabled persistence foundation |
| [0099](0099-closed-community-persistence-intent.md) | strict PostgreSQL intent with opaque protected connection reference and bounded settings | Accepted for Phase 2D disabled persistence foundation |
| [0100](0100-bounded-protected-reference-resolution.md) | bounded cancellable protected-reference seam with disposable redacted secret bytes | Accepted for Phase 2D disabled persistence foundation |
| [0101](0101-offline-postgresql-identity-migration.md) | pinned Npgsql provider and offline generated five-table initial migration | Accepted for Phase 2D disabled persistence foundation |
| [0102](0102-hardened-unopened-postgresql-data-source.md) | strict protected payload parsing and hardened disposable unopened Npgsql data source | Accepted for Phase 2D disabled persistence foundation |
| [0103](0103-unregistered-identity-create-or-link-adapter.md) | narrow serializable create-or-link EF adapter without runtime registration | Accepted for Phase 2D disabled persistence foundation |
| [0104](0104-bounded-identity-repository-reader.md) | exact no-tracking Identity reads with capped validated session and token snapshots | Accepted for Phase 2D disabled persistence foundation |
| [0105](0105-unregistered-identity-unlink-adapter.md) | narrow serializable unlink with exact ownership and final-identity protection | Accepted for Phase 2D disabled persistence foundation |
| [0106](0106-unregistered-refresh-token-rotation-adapter.md) | narrow serializable hashed-token rotation with optimistic revision updates | Accepted for Phase 2D disabled persistence foundation |
| [0107](0107-unregistered-authorization-code-consumer.md) | serializable hashed authorization-code consumption with exact redirect and PKCE checks | Accepted for Phase 2D disabled persistence foundation |
| [0108](0108-unregistered-token-family-revocation-adapter.md) | bounded idempotent serializable session and hashed-token family revocation | Accepted for Phase 2D disabled persistence foundation |
| [0109](0109-unregistered-single-session-logout-adapter.md) | serializable exact-session logout with complete bounded family revocation | Accepted for Phase 2D disabled persistence foundation |
| [0110](0110-unregistered-account-wide-logout-adapter.md) | bounded serializable account security-version increment and all-family revocation | Accepted for Phase 2D disabled persistence foundation |
| [0111](0111-unregistered-composed-identity-workflow-repository.md) | no-new-behavior composition of reviewed adapters behind the complete Identity repository port | Accepted for Phase 2D disabled persistence foundation |
| [0112](0112-owned-unregistered-postgresql-repository-composition.md) | one disposable redacted lifetime for unopened Npgsql, EF contexts and complete repository | Accepted for Phase 2D disabled persistence foundation |
| [0113](0113-explicit-disposable-postgresql-acceptance.md) | explicit loopback-only disposable PostgreSQL migration, rollback and concurrency acceptance | Accepted for Phase 2D disabled persistence foundation |
| [0114](0114-bounded-postgresql-serializable-retry.md) | bounded retry of definitively aborted PostgreSQL create-or-link transactions | Accepted for Phase 2D disabled persistence foundation |
| [0115](0115-portable-verify-full-without-mandatory-revocation.md) | portable VerifyFull chain and hostname validation without mandatory optional revocation | Accepted for Phase 2D disabled persistence foundation |
| [0116](0116-bounded-exact-schema-readiness-probe.md) | bounded read-only exact migration readiness with generic closed outcomes | Accepted for Phase 2D disabled persistence foundation |
| [0117](0117-unregistered-short-lived-runtime-readiness-adapter.md) | unregistered short-lived schema and exact-reference readiness evidence | Accepted for Phase 2D disabled persistence foundation |
| [0118](0118-bounded-protected-reference-readiness-coordinator.md) | one bounded unregistered proof of exact reference resolution and secret disposal | Accepted for Phase 2D disabled persistence foundation |
| [0119](0119-current-user-windows-credential-read-adapter.md) | read-only current-user Credential Manager adapter with namespacing and zeroed buffers | Accepted for Phase 2D disabled persistence foundation |
| [0120](0120-owned-unopened-repository-bootstrap.md) | bounded connection-reference resolution into an owned unopened repository composition | Accepted for Phase 2D disabled persistence foundation |
| [0121](0121-explicit-credential-manager-postgresql-acceptance.md) | opt-in real Windows Credential Manager, hardened PostgreSQL and schema-evidence acceptance | Accepted for Phase 2D disabled persistence foundation |
| [0122](0122-es256-and-google-registration-payload-validation.md) | exact P-256 PKCS#8 signing key and strict Google registration payload readiness | Accepted for Phase 2D disabled persistence foundation |
| [0123](0123-owned-non-exporting-es256-signing-handle.md) | disposable non-exporting bounded ES256 signing primitive | Accepted for Phase 2D disabled persistence foundation |
| [0124](0124-bounded-access-token-envelope-policy.md) | exact short-lived claims and current-state validation without serialization | Accepted for Phase 2D disabled identity foundation |
| [0125](0125-canonical-es256-access-token-codec.md) | canonical bounded compact JWT with strict ES256 verification | Accepted for Phase 2D disabled identity foundation |
| [0126](0126-unregistered-access-token-issuance-admission.md) | active-account and live-owned-session gate before token issuance | Accepted for Phase 2D disabled identity foundation |
| [0127](0127-pure-google-authorization-request.md) | fixed Google OpenID authorization URI with state, nonce and PKCE S256 | Accepted for Phase 2D disabled identity foundation |
| [0128](0128-single-use-provider-authorization-attempt.md) | hashed single-use provider state with opaque PKCE-verifier ownership | Accepted for Phase 2D disabled identity foundation |
| [0129](0129-bounded-in-memory-provider-attempt-reference.md) | unregistered atomic attempt reference with zeroized transient verifier | Accepted for Phase 2D disabled identity foundation |
| [0130](0130-strict-google-callback-and-exchange-port.md) | exact code-or-error callback and token-free verified-identity exchange port | Accepted for Phase 2D disabled identity foundation |
| [0131](0131-unregistered-google-callback-coordinator.md) | ordered state consume, one-use verifier, exchange and secret disposal | Accepted for Phase 2D disabled identity foundation |
| [0132](0132-token-response-and-jwks-verification-seams.md) | bounded token response parsing and token-free JWKS verification seams | Accepted for Phase 2D disabled identity foundation |
| [0133](0133-local-google-rs256-id-token-verification.md) | bounded immutable JWKS and local RS256 signature/claim verification | Accepted for Phase 2D disabled identity foundation |
| [0134](0134-bounded-single-flight-google-jwks-cache.md) | bounded fail-closed single-flight cache for immutable Google JWKS snapshots | Accepted for Phase 2D disabled identity foundation |
| [0135](0135-fixed-https-google-jwks-source.md) | fixed HTTPS Google JWKS source with timeout, redirect and response bounds | Accepted for Phase 2D disabled identity foundation |
| [0136](0136-fixed-https-google-token-endpoint-transport.md) | fixed HTTPS Google code exchange with protected registration and bounded response | Accepted for Phase 2D disabled identity foundation |
| [0137](0137-owned-unregistered-google-exchange-composition.md) | owned unregistered token, JWKS cache and local-verifier composition | Accepted for Phase 2D disabled identity foundation |
| [0138](0138-owned-unregistered-google-callback-flow.md) | owned unregistered attempt-store, callback and verified-exchange flow | Accepted for Phase 2D disabled identity foundation |
| [0139](0139-strict-google-callback-query-parser.md) | strict decoded Google callback query into the normalized callback contract | Accepted for Phase 2D disabled identity foundation |
| [0140](0140-hashed-server-owned-google-callback-correlation.md) | hashed server-owned browser reference resolves callback attempts outside query data | Accepted for Phase 2D disabled identity foundation |
| [0141](0141-owned-google-authorization-attempt-preparation.md) | owned CSPRNG Google attempt preparation with atomic private-state storage | Accepted for Phase 2D disabled identity foundation |
| [0142](0142-framework-neutral-google-callback-cookie-policy.md) | exact secure callback-cookie metadata without HTTP emission | Accepted for Phase 2D disabled identity foundation |
| [0143](0143-generic-google-callback-browser-response.md) | bounded generic no-store callback response with mandatory cookie deletion | Accepted for Phase 2D disabled identity foundation |
| [0144](0144-bounded-google-callback-request-adapter.md) | bounded decoded query and borrowed-cookie adapter to generic browser response | Accepted for Phase 2D disabled identity foundation |
| [0145](0145-framework-neutral-google-callback-response-writer.md) | exact status-header-deletion-body order over a fake host sink | Accepted for Phase 2D disabled identity foundation |
| [0146](0146-fake-only-google-callback-host-coordinator.md) | fake-only bounded request-to-response callback host orchestration | Accepted for Phase 2D disabled identity foundation |
| [0147](0147-owned-unregistered-google-authorization-host.md) | owned preparation, verified callback and fake browser-response composition | Accepted for Phase 2D disabled identity foundation |
| [0148](0148-unregistered-aspnet-google-callback-adapters.md) | strict owned ASP.NET callback input and reviewed response output without route registration | Accepted for Phase 2D disabled identity foundation |
| [0149](0149-owned-unregistered-aspnet-google-authorization-host.md) | owned strict ASP.NET callback composition without route or runtime registration | Accepted for Phase 2D disabled identity foundation |
| [0150](0150-unregistered-aspnet-google-authorization-start-response.md) | exact owned ASP.NET authorization redirect and secure cookie output without registration | Accepted for Phase 2D disabled identity foundation |
| [0151](0151-owned-aspnet-google-start-composition.md) | owned preparation-to-secure-redirect composition without route registration | Accepted for Phase 2D disabled identity foundation |
| [0152](0152-pure-guest-mode-account-boundary.md) | local Guest Mode remains account-free while every remote operation is independently gated | Accepted for Phase 2D disabled identity foundation |
| [0153](0153-disabled-email-authentication-security-contracts.md) | canonical email, opaque password ports and hashed one-use recovery without runtime behavior | Accepted for Phase 2D disabled identity foundation |
| [0154](0154-pure-email-credential-transitions.md) | exact-revision registration, verification and recovery with purpose-bound one-use proofs | Accepted for Phase 2D disabled identity foundation |
| [0155](0155-atomic-email-credential-repository-port.md) | atomic canonical-address credentials and exact one-use proof consumption | Accepted for Phase 2D disabled identity foundation |
| [0156](0156-unregistered-email-sign-in-coordinator.md) | generic email sign-in over opaque verification and exact active-account admission | Accepted for Phase 2D disabled identity foundation |
| [0157](0157-atomic-account-email-registration.md) | atomic account-plus-email registration with generic address-race behavior | Accepted for Phase 2D disabled identity foundation |
| [0158](0158-owned-email-verification-proof-preparation.md) | owned raw-token lifetime with digest-only proof reservation and rollback | Accepted for Phase 2D disabled identity foundation |
| [0159](0159-owned-email-verification-completion.md) | exact proof/revision verification with owned presented-token disposal | Accepted for Phase 2D disabled identity foundation |
| [0160](0160-owned-email-password-recovery-flow.md) | purpose-bound recovery preparation and exact opaque-password replacement | Accepted for Phase 2D disabled identity foundation |
| [0161](0161-staged-password-credential-lease.md) | commit-or-rollback ownership for newly created opaque password references | Accepted for Phase 2D disabled identity foundation |
| [0162](0162-provider-neutral-authenticated-session-bootstrap.md) | exact active-account session/family creation with pre-hashed refresh metadata | Accepted for Phase 2D disabled identity foundation |
| [0163](0163-owned-refresh-credential-bootstrap-lease.md) | disposable raw refresh ownership transferred only after atomic session creation | Accepted for Phase 2D disabled identity foundation |
| [0164](0164-unregistered-session-bootstrap-writer.md) | serializable exact-account creation of one session and first hashed refresh record | Accepted for Phase 2D disabled persistence foundation |
| [0165](0165-owned-authenticated-token-pair.md) | dual credential ownership transferred only after exact session persistence | Accepted for Phase 2D disabled identity foundation |
| [0166](0166-owned-canonical-access-token-adapter.md) | canonical ES256 issuance copied into a clearable exact-session lease | Accepted for Phase 2D disabled identity foundation |
| [0167](0167-unregistered-account-security-state-reader.md) | exact no-tracking account security-version read for token issuance | Accepted for Phase 2D disabled persistence foundation |
| [0168](0168-owned-repository-session-seams.md) | lifetime-bound session writer and security reader in owned repository composition | Accepted for Phase 2D disabled composition |
| [0169](0169-csprng-keyed-refresh-credential-lease.md) | CSPRNG raw refresh ownership with non-exporting HMAC-SHA256 persistence hash | Accepted for Phase 2D disabled identity foundation |
| [0170](0170-owned-unregistered-authenticated-token-service.md) | lifetime-owned atomic access/refresh session composition | Accepted for Phase 2D disabled identity foundation |
| [0171](0171-protected-key-authenticated-token-service-builder.md) | bounded protected-key resolution into an owned unregistered token service | Accepted for Phase 2D disabled identity foundation |
| [0172](0172-provider-neutral-owned-sign-in-completion.md) | generic owned account-to-token completion with exact cleanup | Accepted for Phase 2D disabled identity foundation |
| [0173](0173-owned-authenticated-account-lease-adapters.md) | exact email and external-identity outcomes into one owned account lease | Accepted for Phase 2D disabled identity foundation |
| [0174](0174-unified-email-external-sign-in-completion.md) | both accepted sign-in outcomes through one owned completion boundary | Accepted for Phase 2D disabled identity foundation |
| [0175](0175-owned-disabled-authenticated-sign-in-composition.md) | owned disabled email/external sign-in and token-service composition | Accepted for Phase 2D disabled identity foundation |
| [0176](0176-protected-reference-authenticated-sign-in-builder.md) | bounded protected-key builder for the owned disabled sign-in composition | Accepted for Phase 2D disabled identity foundation |
| [0177](0177-three-reference-authenticated-sign-in-bootstrap.md) | owned three-reference repository and authenticated sign-in bootstrap | Accepted for Phase 2D disabled identity foundation |
| [0178](0178-verified-external-identity-sign-in-coordinator.md) | verified identity through atomic create-or-link into owned sign-in completion | Accepted for Phase 2D disabled identity foundation |
| [0179](0179-owned-google-callback-to-sign-in-composition.md) | owned verified Google callback through create-or-link and token completion | Accepted for Phase 2D disabled identity foundation |
| [0180](0180-decoded-query-authenticated-sign-in-entry.md) | borrowed decoded query and correlation through owned authenticated sign-in | Accepted for Phase 2D disabled identity foundation |
| [0181](0181-bounded-authenticated-google-callback-request-adapter.md) | bounded authenticated callback request adapter with borrowed correlation | Accepted for Phase 2D disabled identity foundation |
| [0182](0182-owned-authenticated-google-callback-request-composition.md) | owned authenticated callback request operation/disposal gate | Accepted for Phase 2D disabled identity foundation |
| [0183](0183-protected-authenticated-google-callback-request-bootstrap.md) | protected-reference bootstrap into owned authenticated callback composition | Accepted for Phase 2D disabled identity foundation |
| [0184](0184-four-reference-authenticated-google-callback-builder.md) | final four-reference authenticated Google callback builder | Accepted for Phase 2D disabled identity foundation |
| [0185](0185-owned-google-preparation-authenticated-callback-composition.md) | owned preparation and authenticated callback composition | Accepted for Phase 2D disabled identity foundation |
| [0186](0186-bounded-google-authorization-preparation-request-adapter.md) | strict preparation request bounds before owned flow invocation | Accepted for Phase 2D disabled identity foundation |
| [0187](0187-bounded-owned-google-preparation-composition.md) | final bounded preparation-to-authenticated-callback ownership | Accepted for Phase 2D disabled identity foundation |
| [0188](0188-google-authenticated-foundation-closure-audit.md) | closure and isolation audit of the authenticated Google foundation | Accepted for Phase 2D disabled identity foundation |
| [0189](0189-google-runtime-activation-decision.md) | direct Google runtime activation remains rejected | Accepted for Phase 2D disabled identity foundation |
| [0190](0190-disabled-google-authenticated-runtime-activation-intent.md) | strict unconsumed Google runtime activation intent | Accepted for Phase 2D disabled identity foundation |
| [0191](0191-pure-google-runtime-activation-admission.md) | pure exact alignment of disabled runtime configuration | Accepted for Phase 2D disabled identity foundation |
| [0192](0192-complete-google-runtime-builder-values.md) | complete non-secret final-builder values in activation intent | Accepted for Phase 2D disabled identity foundation |
| [0193](0193-unregistered-google-runtime-plan-bootstrap.md) | admitted plan into final owned composition without registration | Accepted for Phase 2D disabled identity foundation |
| [0194](0194-unregistered-google-runtime-startup-coordinator.md) | configuration-first staged handler startup coordinator | Accepted for Phase 2D disabled identity foundation |
| [0195](0195-one-shot-google-runtime-startup-lifetime.md) | one-shot startup and disposal ownership | Accepted for Phase 2D disabled identity foundation |
| [0196](0196-google-runtime-lifetime-operation-facade.md) | preparation and callback operations under the startup lifetime gate | Accepted for Phase 2D disabled identity foundation |
| [0197](0197-bind-google-preparation-to-admitted-values.md) | bind preparation origin and client ID to exact admission | Accepted for Phase 2D disabled identity foundation |
| [0198](0198-google-runtime-ownership-audit.md) | complete handler, secret, repository, key and result ownership audit | Accepted for Phase 2D disabled identity foundation |
| [0199](0199-google-runtime-activation-review-remains-blocked.md) | production activation checklist with all exposure decisions still blocked | Accepted; activation remains blocked |
| [0200](0200-unregistered-fixed-google-handler-factory.md) | exact unregistered handler policy for fixed Google transports | Accepted for Phase 2D disabled identity foundation |
| [0201](0201-shutdown-admission-before-google-runtime-drain.md) | close runtime admission before uncancelled owned shutdown drain | Accepted for Phase 2D disabled identity foundation |
| [0202](0202-unregistered-google-host-lifetime-policy.md) | fail-closed startup and bounded stop observation with retained disposal | Accepted for Phase 2D disabled identity foundation |
| [0203](0203-four-reference-google-runtime-readiness-admission.md) | fresh schema evidence bound exactly to all four activation references | Accepted for Phase 2D disabled identity foundation |
| [0204](0204-bounded-four-reference-readiness-source.md) | bounded four-secret proof into short-lived schema evidence | Accepted for Phase 2D disabled identity foundation |
| [0205](0205-readiness-gated-google-host-lifetime.md) | prevent runtime construction until exact readiness admission | Accepted for Phase 2D disabled identity foundation |
| [0206](0206-value-free-google-runtime-audit-envelope.md) | value-free versioned audit events with bounded no-retry delivery | Accepted for Phase 2D disabled identity foundation |
| [0207](0207-fail-closed-readiness-audit-before-runtime.md) | require delivered readiness audit before any runtime construction | Accepted for Phase 2D disabled identity foundation |
| [0208](0208-close-runtime-when-startup-audit-unavailable.md) | close constructed runtime when accepted-startup audit is unavailable | Accepted for Phase 2D disabled identity foundation |
| [0209](0209-observe-google-runtime-startup-failures.md) | observe rejected, failed and cancelled startup after owned cleanup | Accepted for Phase 2D disabled identity foundation |
| [0210](0210-observe-google-authorization-preparation.md) | observe authorization preparation without changing owned results | Accepted for Phase 2D disabled identity foundation |
| [0211](0211-observe-google-callback-completion.md) | observe callback completion without inspecting owned token results | Accepted for Phase 2D disabled identity foundation |
| [0212](0212-observe-google-runtime-shutdown.md) | observe exactly one post-transition runtime shutdown outcome | Accepted for Phase 2D disabled identity foundation |
| [0213](0213-local-media-library-ui.md) | expose validated local sound and video-meme import in the desktop App | Accepted for the local desktop product |
| [0214](0214-persisted-media-library-playlist-editor.md) | restore validated local media and create/add persisted playlists | Accepted for the local desktop product |
| [0215](0215-complete-local-playlist-editor.md) | inspect, rename, reorder, remove and exact-revision delete local playlists | Accepted for the local desktop product |
| [0216](0216-controlled-reference-audio-action.md) | resolve opaque controlled audio references only at gated execution | Accepted for the disabled local-media foundation |
| [0217](0217-versioned-controlled-media-binding.md) | persist and transport exact controlled media kind/reference bindings | Accepted for the disabled local-media foundation |
| [0218](0218-controlled-media-key-assignment-ui.md) | assign selected controlled media to the reviewed physical key | Accepted for the local desktop product |
| [0219](0219-quick-setup-local-authoring-surface.md) | one-page offline request, key capture, review and save flow over existing safe actions | Accepted for Phase 1 |
| [0220](0220-explicit-website-quick-setup-proposal.md) | exact credential-free HTTPS website proposals in the deterministic Quick Setup path | Accepted for Phase 1 |
| [0221](0221-quick-setup-confirmed-device-selection.md) | reuse Agent-confirmed physical-device selection directly inside Quick Setup | Accepted for Phase 1 |
| [0222](0222-quick-setup-default-readiness-surface.md) | open on Quick Setup and derive one honest readiness summary from existing state | Accepted for Phase 1 |
| [0223](0223-reviewed-notepad-text-sequence.md) | exact reviewed Notepad, bounded-delay and final-text exception to the sequence policy | Accepted for Phase 1 |
| [0224](0224-target-bound-notepad-text-action.md) | exact new-process Notepad text through a bounded, process-matched UI Automation boundary | Accepted for Phase 1 |
| [0225](0225-session-global-key-override.md) | opt-in session-only global suppression for assigned scan codes on every keyboard | Accepted for Phase 1 |
