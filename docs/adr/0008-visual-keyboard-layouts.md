# ADR 0008: Versioned visual keyboard layouts and bounded live state

- Status: Accepted
- Date: 2026-07-18

## Context

The editor must display an accurate physical keyboard, identify input from one selected Raw Input device, and let a user create a Notepad binding by clicking or capturing a key. Numpad Num Lock variants and main/numpad keys can share labels or virtual keys, so display text is not a reliable physical identity. The product must not become a keylogger or add a Driver to support the visualization.

## Decision

Store built-in layouts as embedded, strict JSON with schema/content version 1. A layout defines bounded geometry, group, scan code, extended flag, allowed virtual-key variants, and Num Lock behavior. Validation rejects unknown JSON members, unsupported versions, invalid geometry, duplicate key IDs, duplicate scan/extended identities, and zero or ambiguous mappings before a layout is activated.

Ship two initial templates: a complete 17-key standalone numpad and a 104-key ANSI full-size keyboard. The WPF designer uses one reusable Canvas/ItemsControl path for both templates; it keeps the physical canvas left-to-right when the surrounding editor is right-to-left.

The Agent exposes only bounded transient visualization state: current pressed keys, one last normalized event, and one last non-repeat key-down plus monotonic sequence numbers. It does not retain or persist a raw event stream or translate input to text. Repeat key-downs do not create visual transitions. Device removal clears current pressed state. Capture accepts the first non-repeat key-down from the selected device, Escape cancels, and the Agent expires capture after 15 seconds.

Bindings use stable device ID plus scan code, extended flag, and transition as physical execution identity. Virtual key and modifiers remain diagnostic/capture metadata because Num Lock changes them for the same numpad key. Repeat execution remains disabled. Nickname and selected layout are stored in the existing SQLite AppSettings table under a SHA-256-derived key and are validated before use.

## Consequences

- Additional layouts can be introduced without a new WPF control, but each layout requires validation and mapping tests.
- ANSI 104 is not an ISO/JIS/vendor-specific geometry; unmatched physical events remain visible in a bounded Unmapped list.
- Snapshot polling is faster while a device/capture is active, increasing local IPC traffic in exchange for responsive highlighting.
- Live visualization remains non-exclusive: the foreground application continues to receive the key.
- No Driver, hook, elevation, character logging, or files outside the configured data root are required.
