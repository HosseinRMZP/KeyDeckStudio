# ADR 0062: Inert approved-plan key assignment

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Approved plans and compilation existed independently from binding persistence. A caller must not
compile provider output directly, assign an older plan revision, bypass opaque-resource validation,
or execute an action as part of assignment.

## Decision

Add an unregistered `AutomationPlanAssignmentService`. It accepts only an existing plan ID, exact
reviewed plan revision, binding ID, operation ID and expected assignment revision. It loads the
stored approved snapshot, rejects revision drift, revalidates it, compiles through the trusted
resource resolver for the physical trigger already present in the plan, then submits the inert
`KeyBinding` to a new idempotent optimistic `IAutomationPlanBindingWriter` boundary.

Return closed plan-missing, plan-stale, invalid, unsupported, resource, assignment-stale, conflict,
applied and exact-replay outcomes. Cancellation propagates at every asynchronous boundary. This
slice adds no writer adapter, execution, Agent registration, IPC or UI.

## Consequences

- Provider proposals still cannot assign themselves; explicit approval and stored revision are
  prerequisites.
- Resource paths are resolved only by trusted adapters during compilation and are never accepted
  from the assignment request.
- Binding persistence can add transactional replay semantics without changing the coordinator.
- Production key assignment remains disabled until the writer and App/Agent route are reviewed.
