# Phase 0 environment record

Observed on 2026-07-17 before implementation:

| Item | Observation |
|---|---|
| OS | Windows x64, build 26200 / 25H2 |
| PowerShell | 7.5.8 |
| Git | 2.42.0.windows.2; repository already initialized with no commits |
| .NET host | 10.0.10 x64, `win-x64` |
| Windows Desktop runtime | 10.0.10 |
| .NET SDK | no system SDK was installed |

For this verification only, the official .NET SDK 10.0.302 Windows x64 archive was
downloaded and checksum-verified, then extracted below `.artifacts/dotnet`. It was not
installed system-wide and is excluded from Git. `tools/scripts/Invoke-RepoDotNet.ps1`
also redirects CLI home, NuGet packages, caches, AppData, LocalAppData, and temporary
files below `.artifacts` so build/test operations do not write outside the project.

The Git working directory is owned by a different SID than the execution identity, so
automation uses a command-local `safe.directory` option. Global Git configuration is
not modified.

Hardware-dependent Raw Input acceptance was not inferred from environment inspection;
it requires the interactive procedure in [MANUAL_TEST_PHASE1.md](MANUAL_TEST_PHASE1.md).
