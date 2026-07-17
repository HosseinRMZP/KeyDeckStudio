# ADR 0003: Agent is a per-user process

- Status: Accepted
- Date: 2026-07-17

## Context

Input capture, tray UI, future overlays/audio, and foreground desktop integration belong to the interactive Windows session. A Windows Service runs in a different session and complicates desktop interaction and privilege boundaries. Keeping all behavior in the WPF process would stop bindings whenever the editor closes and would mix UI failure with input/action lifetime.

## Decision

Run one `KeyDeckStudio.Agent` process per signed-in user session. It owns Raw Input registration, device state, operational state/tray, binding evaluation, bounded sequential action execution, durable configuration access, and diagnostics production. `KeyDeckStudio.App` is an independently closable WPF editor/monitor and communicates through `CurrentUserOnly` local IPC whose instance name includes the Windows session ID.

Both run unelevated. The Agent is not a Windows Service and Phase 1 does not install a service or scheduled privileged component. App-owned startup may locate/start the per-user Agent, but single-instance coordination prevents duplicate input owners. Agent exit is an explicit tray/command action; hiding/closing the main window does not silently stop it.

## Consequences

- Bindings can continue after the editor window closes, and an App crash need not stop the Agent.
- Two executables and a versioned IPC contract require lifecycle, reconnect, compatibility, and integration tests.
- User-session startup and packaging remain Phase 7 work; development startup can be explicit.
- A hung Agent affects the software emergency chord, so bounded work and fail-safe process recovery are important.
- Future privileged tasks require a separate, narrowly scoped design; elevation is not added to this Agent.
