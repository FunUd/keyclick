# Dependencies and Licensing Inventory

Last updated: 2026-12-04

## 1. Runtime Prerequisites (Framework-Dependent)

| Component | Version | License | Bundled in Release? | Notes |
|---|---|---|---|---|
| .NET 10 Desktop Runtime (win-x64) | 10.x LTS | Microsoft .NET Library License / MIT (WPF source) | No | End users install from Microsoft separately |
| Windows 11 x64 OS APIs (Win32, UI Automation) | Windows 11 | Windows OS component | No | Standard OS APIs (`User32`, `Shell32`, `Dwmapi`, `UIAutomationClient`) |

## 2. Application Projects (`src/*`)

| Project | Target Framework | External NuGet Dependencies | Notes |
|---|---|---|---|
| `KeyClick.Contracts` | `net10.0` | None (0) | DTOs and IPC framing protocol |
| `KeyClick.Core` | `net10.0` | None (0) | Hint generation, matching, sorting, settings, session state |
| `KeyClick.AutomationHost` | `net10.0-windows` | None (0) | Out-of-process UIA MTA worker |
| `KeyClick.App` | `net10.0-windows` | None (0) | WPF overlay, input hooks, tray UI, session controller |

## 3. Test Projects (`tests/*`) — Development Only

| Package | Project(s) | License | Redistributed? | Source |
|---|---|---|---|---|
| `Microsoft.NET.Test.Sdk` | `KeyClick.Core.Tests`, `KeyClick.IntegrationTests` | MIT | No | NuGet |
| `MSTest.TestAdapter` | `KeyClick.Core.Tests`, `KeyClick.IntegrationTests` | MIT | No | NuGet |
| `MSTest.TestFramework` | `KeyClick.Core.Tests`, `KeyClick.IntegrationTests` | MIT | No | NuGet |

Exact resolved package versions and transitive dependencies are locked in:
- `tests/KeyClick.Core.Tests/packages.lock.json`
- `tests/KeyClick.IntegrationTests/packages.lock.json`
