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
