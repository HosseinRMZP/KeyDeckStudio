# ADR 0001: Windows desktop stack

- Status: Accepted
- Date: 2026-07-17

## Context

The product targets Windows 11 x64 and needs mature desktop input interop, tray behavior, localization/RTL, media windows in later phases, dependency injection, and a testable domain. Native AOT would add friction around WPF, P/Invoke, reflection-based infrastructure, and integrations without solving a Phase 1 problem.

## Decision

Use C# on .NET 10 LTS with WPF and MVVM for the desktop App. Use `Microsoft.Extensions.Hosting`, dependency injection, configuration, and structured logging in composition roots. Use nullable reference types, implicit usings, central package management, analyzers, and deterministic Release settings.

Keep Core platform-neutral and place Win32, EF Core, and WPF behind Application contracts. Use EF Core with SQLite for local persistence. A future Community backend is a separate ASP.NET Core/PostgreSQL deployable, not hosted inside the desktop process.

Do not use Native AOT in the first version. Target Windows 11 x64 explicitly rather than claiming cross-platform behavior.

## Consequences

- WPF provides stable Windows interop and a mature accessibility/localization model, but the UI is Windows-only.
- MVVM and inward dependencies add contracts/projects but permit deterministic tests and keep callbacks/UI thin.
- Framework-dependent development needs the pinned .NET SDK/runtime; packaging decisions are deferred to Phase 7.
- Package versions are centrally pinned and upgrades require build/test evidence.
- WinUI/Avalonia/WinForms and Native AOT are rejected for this revision; this can be revisited only with a measured product need.
