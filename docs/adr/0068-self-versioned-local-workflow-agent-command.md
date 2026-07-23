# ADR 0068: Self-versioned local workflow Agent command

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The production-disabled local workflow facade needs an eventual App-to-Agent
boundary because the Agent owns durable writes. Replacing IPC protocol `v9`
would disrupt the accepted Phase 1 App and Agent, while adding unbounded or
loosely typed proposal JSON would weaken the existing trust boundary.

## Decision

Keep IPC protocol `v9` and add one optional `SubmitLocalAutomationWorkflow`
request kind whose payload has its own schema version. Schema version one uses
closed enums, typed trigger and step records, explicit operation identifiers,
optimistic revisions, UTC time and bounded collections/text/reference fields.
The transient original intent is required for exact approval but may not be
logged or persisted.

The Named Pipe decoder validates the entire payload before dispatch. Production
registers an explicit Agent feature option from the false-by-default
`LocalAutomationWorkflow` future flag. The Agent returns `FEATURE_DISABLED`
without calling a repository while the gate is false. Even when explicitly
enabled, this slice returns `FEATURE_NOT_CONFIGURED`; wiring the workflow and
repositories is a later reviewed change.

## Consequences

- Existing protocol `v9` requests and the pipe name remain compatible.
- Unknown workflow schemas, malformed identifiers/revisions, unsafe trigger or
  step shapes, oversized fields and inconsistent permissions fail before Agent
  dispatch.
- No App UI, database mutation, action execution, media playback, Driver,
  elevation or network behavior is enabled.
