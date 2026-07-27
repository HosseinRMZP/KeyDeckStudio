# ADR 0139: Strict Google callback query parser

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The callback flow accepted only the reviewed normalized callback contract.
Future HTTP query data is untrusted and may contain duplicated, ambiguous,
oversized, unknown or differently cased fields. The query must also not be able
to select another server-side authorization-attempt ID.

## Decision

Add one pure internal parser over already decoded ordered query pairs. The
opaque authorization-attempt ID is supplied separately by a future trusted
correlation boundary and is never read from query data.

Accept exactly two case-sensitive single-value fields: `state` and exactly one
of `code` or `error`. Only `access_denied`, `server_error` and
`temporarily_unavailable` map to the existing closed error enum. Reject empty,
null, duplicate, unknown, oversized, control-containing, noncanonical and
ambiguous values. The resulting candidate must still pass the complete
normalized-callback policy.

## Consequences

Tests cover successful code and each closed error plus missing, duplicate,
unknown, wrong-case, null, empty, oversized, control, malformed-state,
query-selected attempt-ID and ambiguous inputs. The parser does not parse a raw
URI or claim where the separately supplied attempt ID comes from. No route,
HTTP request handling, cookie, session lookup, network call, migration,
App/Agent reference or durable credential is added.
