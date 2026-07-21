# ADR 0026: Cross-workflow account capabilities

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Individual Phase A policies validated account status locally, but there was no
single auditable matrix proving that suspended, deletion-pending or deleted
accounts cannot start unrelated workflows.

## Decision

Add one pure capability policy covering authentication, session, Creator
Profile, disclosure, deletion and export operations. Accounts gates every
operation; Community independently gates public profile reads. Owner mutations
require Active, logout remains available for session containment, deletion
cancellation requires DeletionPending, and Deleted permits nothing. All denials
map to one generic public rejection.

## Consequences

Future handlers must apply this policy before operation-specific authorization
and mutation. Internal denial reasons stay diagnostic-only and cannot become an
account-status oracle. All feature defaults remain disabled; no endpoint,
service or persistence implementation is introduced.
