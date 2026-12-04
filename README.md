# KeyClick

**KeyClick** is a lightweight, keyboard-centric UI hint selector for Windows 11 x64. Press a global hotkey (`Ctrl + Shift + Space` by default) to display 2- to 3-letter alphabetic hints over interactive UI elements in the active window, then type a hint to invoke, toggle, select, expand, focus, or open a context menu for a control.

## Key Features

- **UIA Operations**: Uses `Invoke`, `Toggle`, `Select`, `Expand`, and `Focus` via Windows UI Automation. A separate context-menu mode sends a right-click to the selected element's UIA clickable point and restores the cursor.
- **Select or Open**: List, data, and tree items that support both selection and invocation let you choose `S` (select) or `O` (open via UIA `Invoke`, not a physical double-click) after entering their hint.
- **Context Menus**: Press the configurable context-menu mode key (`Tab` by default; `F2`–`F12` are also supported) during hint selection, then enter a hint to open that element's context menu. Select a menu item by starting a new hint session.
- **Continuous Selection**: While hints are displayed, press the activation hotkey again to toggle continuous mode. Successful actions automatically rescan the foreground window; press the hotkey again or `Esc` to stop. Focusing an input field or encountering an error ends continuous mode.
- **Process-Isolated UIA Worker**: Runs UIA COM traversal on a dedicated MTA thread inside `KeyClick.AutomationHost.exe`, communicating over user-scoped Named Pipes so hung providers never freeze your desktop or keyboard.
- **IME-Independent Input**: Matches virtual key codes (`A-Z`) directly so hints work even when an IME is active.
- **Per-Monitor DPI v2 & Multi-Monitor Aware**: Renders a click-through, non-activating WPF overlay aligned to the target window.
- **Zero External Runtime NuGet Dependencies**: Built exclusively on .NET 10 LTS and standard Windows APIs.

## Prerequisites

- Windows 11 x64
- [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (framework-dependent deployment)
- .NET 10 SDK (for building from source)

## Build & Test

```powershell
# Build entire solution
dotnet build KeyClick.sln -c Release

# Run unit and UIA integration tests
dotnet test KeyClick.sln -c Release

# Test and create a distributable framework-dependent ZIP
.\eng\Create-ReleasePackage.ps1 -Version 0.1.0-preview.1
```

The ZIP is created under `artifacts/release/<version>/`. It contains the app,
the required AutomationHost, and the license/third-party notices. The .NET 10
Desktop Runtime (x64) is required on the target PC and is not bundled.

## GitHub Releases

Pull requests run the release checks and package validation. To publish a
release, push a version tag such as `v1.2.3`; GitHub Actions runs the checks,
creates `KeyClick-v1.2.3-win-x64.zip`, and attaches it to a GitHub Release with
generated release notes. A manual workflow run creates a downloadable Actions
artifact without publishing a GitHub Release.

Release binaries are currently unsigned. Code signing can be added when a
signing certificate and its secure CI secret are available.

## Architecture & Documentation

- [Specification](spec.md)
- [Implementation TODO](TODO.md)
- [Dependencies & Licensing](DEPENDENCIES.md)
- [Third-Party Notices](THIRD-PARTY-NOTICES.md)
- [License (MIT)](LICENSE)
