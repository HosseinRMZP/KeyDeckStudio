# KeyDeck Studio

KeyDeck Studio turns keys from a Windows keyboard, numpad, or a separate USB keyboard into device-scoped actions. Its documented long-term direction also includes creator media libraries and a moderated Community platform. The repository contains the accepted **Phase 0 documentation/scaffolding and Phase 1 vertical slice**, plus narrowly reviewed local action extensions. Community, online AI, media/overlay, OBS, pack import, global key blocking, and per-device exclusive input are not implemented.

## Phase 1 vertical slice

The Phase 1 target is deliberately narrow and real:

- enumerate keyboard devices with Windows Raw Input;
- select one device and capture a physical Numpad 1 key;
- persist a binding that launches Notepad;
- execute the binding only for the selected device;
- ignore key repeat so one hold does not launch repeatedly;
- expose Enabled/Disabled state, an emergency toggle, and basic diagnostics;
- preserve the binding after an App/Agent restart.

The default input mode is `NonExclusivePerDevice`: KeyDeck Studio can identify the originating keyboard and restrict its own binding, but **does not consume the key**. The same keystroke can still reach the foreground application. No Driver is generated or installed, no certificate is installed, and normal use does not require Administrator privileges.

The Designer can also assign a user-reviewed absolute `HTTPS` address. The Agent validates and persists the normalized address, then asks Windows to open it with the default browser. KeyDeck Studio does not fetch the page, follow redirects, resolve DNS, or accept credentials/non-HTTPS schemes itself. See [ADR 0047](docs/adr/0047-reviewed-https-website-action.md).

Local profiles and layers can hold different bindings for the same physical
key. Legacy bindings migrate into one default layer, switching is
revision-checked by the Agent, and queued work from the previous configuration
is invalidated. These profiles stay on this machine and are unrelated to
creator accounts or Community profiles. See [ADRs 0048-0049](docs/adr/README.md).

## Requirements

- Windows 11 x64
- .NET SDK version selected by `global.json`
- two keyboard-class devices for the complete hardware acceptance test

Inspect the environment and build from PowerShell. The repository scripts keep SDK state,
NuGet packages, temporary files, and verification data below `.artifacts`:

```powershell
dotnet --info
# Only when the pinned SDK is not installed:
.\tools\scripts\Bootstrap-DotNet.ps1
.\tools\scripts\Build.ps1
.\tools\scripts\Test.ps1
```

For verification without touching normal user data, build and start the WPF App with:

```powershell
.\tools\scripts\Run-Phase1.ps1
```

The App connects to an existing per-user Agent or starts the built Agent automatically.
See [the Phase 1 manual test](docs/MANUAL_TEST_PHASE1.md) for the authoritative acceptance flow.

## Portable Phase 1 bundle

Create a framework-dependent Windows x64 bundle without an installer or system
changes. The output remains ignored under `.artifacts/publish/phase1-x64` and
requires the .NET 10 Desktop Runtime (the SDK also satisfies this requirement):

```powershell
.\tools\scripts\Publish-Phase1.ps1
$env:KEYDECKSTUDIO_DATA_ROOT = (Join-Path (Get-Location) '.artifacts\portable-data')
& .\.artifacts\publish\phase1-x64\KeyDeckStudio.App.exe
```

The App and Agent are colocated in the bundle. The App starts the matching
per-user Agent automatically; both remain unelevated.

For a short non-developer walkthrough in Persian, see
[راهنمای راه‌اندازی سریع](docs/QUICK_START_FA.md).

## Safety and privacy

KeyDeck Studio is not a keylogger. Phase 1 evaluates normalized key metadata needed for triggers and does not build a raw keystroke history or store typed text. Diagnostics must not contain secrets, typed text, or complete device-interface paths. The fixed, non-configurable Phase 1 emergency shortcut is `Ctrl+Alt+Shift+F12`: its first non-repeat F12 key-down changes Enabled/Paused to Disabled, or Disabled to Enabled. Holding F12 does not toggle repeatedly.

## Documentation

- [Product specification](docs/PRODUCT_SPEC.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Security threat model](docs/SECURITY.md)
- [Privacy](docs/PRIVACY.md)
- [Testing](docs/TESTING.md)
- [Phase 0 environment record](docs/ENVIRONMENT.md)
- [Roadmap](docs/ROADMAP.md)
- [Action DSL](docs/ACTION_DSL.md)
- [Future pack format](docs/PACK_FORMAT.md)
- [Phase 1 manual test](docs/MANUAL_TEST_PHASE1.md)
- [Architecture decisions](docs/adr/)
- [Community platform](docs/COMMUNITY_PLATFORM.md)
- [Authentication](docs/AUTHENTICATION.md)
- [Media pipeline](docs/MEDIA_PIPELINE.md)
- [Camera effects](docs/CAMERA_EFFECTS.md)
- [Moderation and copyright](docs/MODERATION_AND_COPYRIGHT.md)
- [Cloud sync](docs/CLOUD_SYNC.md)

## Known Phase 1 limitations

- Raw Input distinguishes devices but cannot suppress one device's keystroke.
- Identical keyboards without serial numbers can be ambiguous after a USB-port change.
- Device nicknames and assigned visual layouts are stored locally. A dedicated multi-key
  press-to-pair flow and explicit ambiguity warning for serial-less identical devices remain deferred.
- The Phase 1 binding is an exact first key-down trigger; general Press/Hold/debounce/cooldown semantics are not implemented yet.
- Remote Desktop, virtual machines, KVM software, and some vendor utilities may merge or virtualize keyboards.
- Only the documented Phase 1 action/trigger subset is supported; later-phase UI must remain visibly disabled rather than appear functional.
- The emergency chord is observed, not consumed, in `NonExclusivePerDevice` mode.
