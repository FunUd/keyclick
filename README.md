# KeyClick

**KeyClick** is a lightweight, keyboard-centric UI hint selector for Windows 11 x64. Press a global hotkey (`Ctrl + Shift + Space` by default) to display 2- to 3-letter alphabetic hints over interactive UI elements in the active window, then type a hint to invoke, toggle, select, expand, or focus the control using Windows UI Automation (UIA).

## Key Features

- **Semantic UIA Operations**: Uses `Invoke`, `Toggle`, `Select`, `Expand`, and `Focus` via Windows UI Automation rather than fragile coordinate-based mouse synthesis.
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

# Publish framework-dependent binaries
dotnet publish src/KeyClick.App/KeyClick.App.csproj -c Release -o publish/
dotnet publish src/KeyClick.AutomationHost/KeyClick.AutomationHost.csproj -c Release -o publish/
```

## Architecture & Documentation

- [Specification](spec.md)
- [Implementation TODO](TODO.md)
- [Dependencies & Licensing](DEPENDENCIES.md)
- [Third-Party Notices](THIRD-PARTY-NOTICES.md)
- [License (MIT)](LICENSE)
