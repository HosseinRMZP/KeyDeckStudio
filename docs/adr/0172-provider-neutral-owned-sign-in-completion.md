# ADR 0172: Provider-neutral owned sign-in completion

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

Provider and email authentication foundations end before session creation. The
owned token service needs one provider-neutral boundary that accepts only a
fully authenticated account snapshot and cannot retain authentication-owned
state after completion.

## Decision

Define an internal owned account lease and a narrow token-pair service port.
The completion coordinator validates the exact account/timeline, requires an
active account, delegates one normalized session-bootstrap request, and always
disposes the account lease.

Only a complete bounded access/refresh pair is transferred to the generic
completion result. Inactive or malformed accounts, token-service rejection,
exceptions, incomplete output and account-disposal failure all produce the
same internal `Failed` result. Caller cancellation propagates after account
cleanup. Result disposal clears both credentials.

## Consequences

Twelve fake-only cases cover success, every account state, invalid timelines,
token rejection/failure, cancellation, account-disposal failure, incomplete
output, credential cleanup and redacted diagnostics. The owned Community token
service implements only the new internal port.

No provider/email adapter, route, runtime registration, response serialization
or UI is added.
