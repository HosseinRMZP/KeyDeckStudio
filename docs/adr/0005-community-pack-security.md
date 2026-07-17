# ADR 0005: Community packs are inert, permissioned data

- Status: Accepted for future Phase 5/6
- Date: 2026-07-17

## Context

Community packs combine user-authored action definitions and media inside an archive. Archives, structured actions, URLs, media parsers, and social metadata are hostile-input surfaces. Allowing executable code would turn profile sharing into arbitrary code distribution and make meaningful preview/permission controls impossible.

## Decision

Define `.keydeckpack` as a versioned ZIP of declarative JSON plus allowlisted inert assets. Import uses streaming path/count/size/ratio/type/hash/schema/compatibility checks in an isolated staging directory before any preview or install. Community content never executes during parsing or preview.

Reject executables, DLLs, installers, native plugins, scripts (including PowerShell, Batch, and JavaScript), links/reparse points, path escapes, undeclared files, and content/type mismatches. Community packs cannot access external files or secrets. Permissions are calculated from the validated action graph and compared with the manifest; the user sees and grants them before install. Grants bind to the exact content/version and are reconsidered on update.

`ShellCommand` and `PluginExecution` are forbidden for Community packs by default. A signature establishes publisher provenance and integrity only; it never bypasses validation, compatibility checks, moderation warnings, or consent. Pack/Community behavior remains unimplemented in Phase 0/1.

## Consequences

- Sharing common profiles/media is possible without distributing native code.
- Some advanced user automation cannot be published as a Community pack and must remain local or wait for a separately sandboxed plugin design.
- Importers require adversarial archive/schema tests and centrally governed limits.
- Permission UX and update re-consent are product requirements, not optional polish.
