# ADR 0066: Durable Phase 1-compatible live-binding writer

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The promotion coordinator requires durable replay semantics. Calling the existing binding
repository and recording an operation separately would leave a crash window, while allowing new
media shapes into live bindings would break protocol version nine.

## Decision

Add an unregistered `AutomationPlanLiveBindingWriter`. Reject any binding not classified as
Phase 1-compatible. For accepted bindings, write the existing live binding and a SHA-256 operation
receipt in one SQLite transaction, reusing the existing binding validation and serialization path.
The receipt binds operation ID to binding identity and exact persisted fingerprint. Exact retries
return replay, mismatched reuse returns conflict, and corrupt receipts fail closed.

Keep at most 128 recent receipts per binding. Add an additive receipt-table migration that does
not alter existing binding rows. Do not register the writer in production DI or add IPC/UI/action
execution behavior.

## Consequences

- A compatible promotion can be retried across restart without another state change.
- The existing one-binding-per-physical-key transaction remains authoritative.
- Controlled video and media-completion actions cannot enter the live Phase 1 table through this
  adapter.
