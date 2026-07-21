# ADR 0030: Server-owned quarantine inspection facts

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-21

## Context

Client declarations and successful byte transfer do not establish actual media
type, matching file signature, malware safety or bounded decode viability.
Uninitialized outcomes must never accidentally pass a future processing gate.

## Decision

Bind immutable server-authored inspection facts to the exact quarantined
reservation revision and opaque quarantine object ID. Malware and decode enums
reserve their zero value for `NotInspected`; missing, unknown and failed outcomes
fail closed. Processing eligibility requires exact detected/declaration MIME
agreement, a matching signature, a clean malware result and a valid bounded
decode. Exact replay is idempotent and conflicting replay is rejected.

## Consequences

Client commands contain no inspection claims. Unsafe but complete inspection
facts are retained as a rejected result; incomplete or malformed facts are
invalid. This phase supplies pure contracts and transitions only. It performs no
file read, byte parsing, scan, decode, worker, storage, route or database work.
