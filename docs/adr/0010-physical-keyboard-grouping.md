# ADR 0010: Group keyboard interfaces by Windows device container

- Status: Accepted
- Date: 2026-07-18

## Context

One physical USB keyboard can expose several keyboard-class Raw Input interfaces. Listing
each interface independently confuses users and can make auxiliary interfaces appear to be
extra keyboards. Grouping only by VID/PID would incorrectly merge two physical keyboards of
the same model.

## Decision

Resolve `DEVPKEY_Device_ContainerId` for each Raw Input interface through Windows SetupAPI.
If SetupAPI cannot associate a Raw Input name on the current system, a strictly validated
HID interface-name fallback locates the same read-only device node through Configuration
Manager; malformed or non-HID names fail closed.
Interfaces with the same non-empty container identifier are presented as one physical
keyboard, and every member handle routes to the representative device identity. Interfaces
whose container cannot be resolved remain separate (fail closed).

Keyboard-class interfaces whose physical container also exposes a Raw Input mouse, plus
known Remote Desktop and terminal-input software keyboards, are marked auxiliary. The UI
hides those rows by default and offers an explicit “show auxiliary interfaces” option. They
remain enumerated and routable, so the classification never disables input or makes the
interface inaccessible.

To preserve existing bindings, the previously selected interface identity is preferred as
the representative when it belongs to a newly grouped container. Otherwise the first stable
enumeration member remains representative. No Driver, elevation, registry write, or device
configuration change is involved.

## Consequences

- Composite keyboard interfaces no longer create duplicate picker rows.
- Two identical models remain distinct when Windows assigns different containers.
- Hardware with missing or incorrect container metadata may still show multiple rows rather
  than risk routing one physical keyboard as another.
- Existing selected-device bindings keep their prior identifier when that interface is still
  present in the physical container.
- Mouse and software helper interfaces no longer clutter the default picker, while advanced
  inspection remains available without changing Windows device state.
