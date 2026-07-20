# UI visual direction

This document records the intended final visual character of KeyDeck Studio. It is a design target,
not authorization to expose Phase 2+ capabilities in the current Phase 0/1 product.

## Target character

- A premium dark graphite gaming surface with restrained gradients, soft depth, thin borders, and
  high-contrast text rather than a flat developer-tool appearance.
- Violet-to-blue accents for selection, live state, focus, and primary actions. Green is reserved
  for healthy/connected state; amber and red are reserved for warning and failure.
- A persistent left navigation rail with compact icons and clear selected-state treatment.
- A top context strip for the active physical device, local profile, operating state, and device
  refresh/scan controls.
- A large central keyboard workspace where the physical layout remains the primary object. Assigned,
  selected, pressed, disabled, and conflicting keys must remain distinguishable without relying on
  color alone.
- A right inspector/action panel that explains the selected key, its reviewed actions, activation
  behavior, and safe editing controls without showing generated code.
- A bottom status strip for Raw Input, selected device, last physical key, queue/health state, and
  conflicts/errors.

## Layout priorities

1. Device and profile context must be visible before editing a key.
2. The keyboard canvas receives the largest share of the window.
3. Key properties and actions remain visible beside the canvas instead of opening many modal dialogs.
4. Advanced controls use progressive disclosure so the first screen remains understandable.
5. The minimum-size, keyboard-focus, contrast, English/Persian, RTL, and left-to-right physical-canvas
   requirements remain mandatory while the visual shell evolves.

## Phase boundary

The reference direction includes concepts such as profiles, layers, plugins, OBS, media, and
community navigation. In the current repository these are visual references only. A later-phase item
must remain absent or explicitly disabled with an explanation until its behavior, security boundary,
tests, and documentation are implemented.

The existing Phase 1 actions—Notepad, a reviewed local application, approved local audio, bounded
text insertion, and bounded action sequences—should eventually be presented through this visual
system without changing their current validation or execution boundaries.

## Implemented foundation

The current Phase 1 shell now provides the graphite background, violet-to-blue accent system,
persistent left navigation, top connection context, rounded panels, selected-device treatment,
selected-key preview, and bottom health strip. Further polish may refine density, typography, and
responsive behavior, but must preserve the tested minimum-size, focus, contrast, RTL, and physical
keyboard-canvas guarantees.
