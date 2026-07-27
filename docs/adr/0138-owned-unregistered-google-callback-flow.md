# ADR 0138: Owned unregistered Google callback flow

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The in-memory single-use attempt store, callback coordinator and fully verified
Google exchange composition were reviewed independently. Their complete
ordering, lifetime and replay behavior still needed one owned executable proof
without registering an HTTP callback.

## Decision

Add one internal disposable callback-flow composition. It owns the bounded
in-memory attempt store and the reviewed exchange composition, gives the same
store to the callback coordinator as both atomic attempt consumer and one-use
PKCE-verifier consumer, and exposes only bounded attempt insertion and
normalized callback completion.

Attempt insertion copies the verifier into owned memory. Callback completion
must first match and consume the hashed state, then remove and clear the
verifier before any code exchange. Provider denial consumes and clears without
network access; replay cannot exchange twice. Composition disposal clears all
pending verifier buffers and releases both fixed-endpoint clients.

## Consequences

Generated keys, one stored attempt and fake token/JWKS handlers prove the
complete callback-to-verified-identity path. Tests also cover wrong-state
recovery, replay, provider denial without network, pending-secret cleanup,
owned-handler disposal and use after disposal. The in-memory store remains a
reference adapter only. No callback query parser, HTTP route, production
registration, migration, App/Agent reference, real network request or durable
credential is added.
