# Versioned action and binding DSL

## Purpose and status

This document is the forward contract for inert, versioned binding/action data, IPC previews, and future pack export. Deserializing a definition must never execute it. The current development build does **not** load this general JSON envelope: it stores typed device-scoped Notepad, selected-application, local-audio, and explicit-text bindings in constrained relational columns. Graph nodes and the general loader below remain unavailable until their stated later phase.

## Forward envelope

An illustrative version 1 binding is:

```json
{
  "schemaVersion": 1,
  "bindingId": "018fd102-7f2c-7f21-9e86-89d6b1ffca42",
  "name": "Selected numpad opens Notepad",
  "enabled": true,
  "deviceFingerprint": "sha256:base64url-value",
  "trigger": {
    "kind": "press",
    "scanCode": 79,
    "virtualKey": 97,
    "extended": false,
    "modifiers": [],
    "repeatPolicy": "ignore",
    "debounceMs": 50,
    "cooldownMs": 0
  },
  "executionPolicy": "ignoreWhileRunning",
  "root": {
    "kind": "action",
    "action": {
      "type": "launchApplication",
      "version": 1,
      "executablePath": "notepad.exe",
      "arguments": [],
      "timeoutMs": 10000
    }
  }
}
```

This is a target contract, not an example accepted by the Phase 1 runtime. When a general loader is introduced, property names define the logical contract; internal entity names may differ, but persisted mappings must preserve supported semantics. IDs are opaque and stable. `schemaVersion` governs the envelope; each action has its own `version` so migrations can be narrow.

## Trigger contract

The physical key identity is `(deviceFingerprint, scanCode, virtualKey, extended)`. Display labels are not identity. Modifier and lock state are explicit conditions, not inferred later from a text label.

Planned domain trigger kinds are `keyDown`, `keyUp`, `press`, `hold`, `doubleTap`, `chord`, `sequence`, `toggle`, and `longPress`. Phase 1 exposes only the fixed Numpad 1 `keyDown` slice with repeat disabled; it has no general trigger-kind selector or duration fields. Future durations are integer milliseconds with finite product limits; negative or overflow values must be rejected.

The emergency chord is product state control, not a user action graph, and therefore cannot be shadowed by a profile binding.

## Graph contract

Planned node discriminators are:

- `action`: one versioned leaf action;
- `sequence`: ordered children, optional stop-on-failure;
- `parallel`: children plus a concurrency cap;
- `delay`: cancellable bounded duration;
- `if`: validated condition and branches;
- `toggle`: named local state and branches;
- `retry`: finite attempts plus bounded backoff.

The development build supports only a flat sequence of two to eight reviewed steps. It
rejects nesting, stops on the first failed step, and permits sequence-only delays of
50–10,000 ms with at most 30,000 ms combined delay. This is not the general graph loader
described here. Future loaders must cap total nodes, nesting depth,
string/array sizes, delays, timeouts, retry count, and parallelism; perform cycle detection
after reference resolution; and reject unknown discriminators. Graphs are acyclic. An import
cannot enable a locally unsupported action by declaring an older schema.

Planned execution policies are `ignoreWhileRunning` (default), `restart`, `queue`, and `allowParallel`. They are not configurable or serialized by Phase 1. Unsupported policies must fail validation once this contract is implemented rather than silently changing behavior.

## Action requirements

Every future general action definition declares:

- stable type discriminator and positive version;
- parameters represented as data, not an interpolated command;
- required permissions;
- a finite timeout and cancellation behavior;
- validation rules and redaction metadata;
- typed success, failure, cancelled, and timeout outcomes.

Raw secrets never appear in the DSL. Definitions contain a secret-reference identifier that is resolved through a Windows-protected store only at execution.

For `launchApplication`, executable path and argument array remain separate. Phase 1 binds the known Notepad application, resolves it to the Windows system directory, and rejects every argument. It does not invoke `cmd.exe`, PowerShell, a shell command string, or environment-driven argument concatenation. Process-lifetime timeout/cancellation is not implemented in this slice. URL/URI launching will use a separate typed action and scheme policy.

## Permissions

Future permission calculation is a pure union over graph nodes. Planned values include `AudioPlayback`, `OverlayDisplay`, `ObsControl`, `OpenUri`, `LaunchKnownApplication`, `KeyboardSimulation`, `HttpRequest`, and `FileReadFromPack`. Phase 1 has no permission engine; it enforces the Notepad allowlist directly. `ShellCommand` and `PluginExecution` are forbidden for Community content by default and are absent in Phase 1.

Permission analysis occurs before save/import and again before execution when context can change. A preview is not proof of authorization if the definition changed; approval binds to a canonical content hash/version.

## Loading and migration

A future loader will perform JSON shape/size validation, schema compatibility, deterministic migration to the current in-memory form, domain validation, permission calculation, and context validation—in that order. Failures must be typed and redact sensitive values. Unknown future versions must not execute. The original invalid payload must not be echoed into normal logs.
