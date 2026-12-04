# KeyClick Implementation TODO

This checklist tracks all implementation, testing, documentation, and compliance milestones for **KeyClick** so any developer or agent can pick up seamlessly from the latest state.

> Reference specification: [spec.md](spec.md)

## Milestone 1: Specification, Licensing & Documentation Setup
- [x] Translate and align `spec.md` in English under the `KeyClick` name
- [x] Add `LICENSE` (MIT)
- [x] Add `THIRD-PARTY-NOTICES.md` and `DEPENDENCIES.md`
- [x] Add `README.md` with build, run, distribution, and architecture overview
- [x] Add `.gitignore` and `.editorconfig`

## Milestone 2: Solution & Project Scaffolding
- [x] Create `KeyClick.sln` and `Directory.Build.props` (`.NET 10`, x64, nullable, implicit usings, zero runtime NuGet policy)
- [x] Create `src/KeyClick.Contracts` (`net10.0`)
- [x] Create `src/KeyClick.Core` (`net10.0`)
- [x] Create `src/KeyClick.AutomationHost` (`net10.0-windows`, `UseWPF=true`, PerMonitorV2 manifest)
- [x] Create `src/KeyClick.App` (`net10.0-windows`, `UseWPF=true`, `WinExe`, PerMonitorV2 manifest)
- [x] Create `tests/KeyClick.Core.Tests` (`net10.0-windows`, MSTest + `packages.lock.json`)
- [x] Create `tests/KeyClick.TestHarness` (`net10.0-windows`, `UseWPF=true`, `WinExe`)
- [x] Create `tests/KeyClick.IntegrationTests` (`net10.0-windows`, MSTest + `packages.lock.json`)

## Milestone 3: Contracts & Core Domain Logic
- [ ] Implement IPC DTOs and length-prefixed JSON framing protocol in `KeyClick.Contracts`
- [ ] Implement `AppSettings`, `HotkeyGesture`, `SettingsValidator`, and `SettingsStore`
- [ ] Implement `HintGenerator`, `HintMatcher`, and `CandidateSorter` (with extensible interfaces)
- [ ] Implement `KeyInputParser` (virtual key code mapping independent of IME)
- [ ] Implement `SessionState` and `SessionStateMachine`

## Milestone 4: AutomationHost (UIA MTA Worker & Named Pipe Server)
- [ ] Implement `WindowResolver` (foreground HWND, PID, DWM extended frame bounds)
- [ ] Implement `ActionResolver` (`ControlType` + UIA Pattern strategy mapping)
- [ ] Implement `CandidateFilter` (visibility, enabled, bounds intersection, deduplication, child preference)
- [ ] Implement `ElementScanner` (Control View traversal with depth/node/candidate caps and exception isolation)
- [ ] Implement `ElementHandleStore` and `ElementExecutor` (pre-execution re-validation + `Invoke`/`Toggle`/`Select`/`Expand`/`Focus`)
- [ ] Implement `UiaWorker` (dedicated MTA thread) and `PipeServer` (user-scoped Named Pipe + parent lifetime monitoring)

## Milestone 5: KeyClick.App (Overlay, Input Hooks, Tray, Settings UI, SessionController)
- [ ] Implement Win32 P/Invoke layer (`User32`, `Shell32`, `Kernel32`, Per-Monitor DPI helpers)
- [ ] Implement `InputThreadHost`, `HotkeyManager` (`RegisterHotKey` + `MOD_NOREPEAT`), and `KeyboardHookHost` (`WH_KEYBOARD_LL` with key-down/up suppression)
- [ ] Implement `NamedPipeAutomationClient` (process lifecycle, timeout kill/restart recovery, health check)
- [ ] Implement `OverlayWindow`, `OverlayPositioner` (DPI/multi-monitor & collision avoidance), and `OverlayRenderer`
- [ ] Implement `TrayIconManager`, `TrayMenu`, `SettingsWindow` (WPF), and `StartupRegistration`
- [ ] Implement `SessionController` wiring hotkey, IPC, overlay, hooks, focus/DPI monitoring, and idle timeout
- [ ] Wire `App.xaml.cs` with single-instance `Mutex`, tray notifications, and graceful shutdown

## Milestone 6: Testing, Integration & Verification
- [ ] Implement comprehensive unit tests in `KeyClick.Core.Tests` (`HintGenerator`, `HintMatcher`, `CandidateSorter`, `ActionResolver`, `SettingsStore`, `SessionStateMachine`, `KeyInputParser`, `MessageProtocol`)
- [ ] Build `KeyClick.TestHarness` hosting all target WPF controls (`Button`, `Hyperlink`, `CheckBox`, `RadioButton`, `ComboBox`, `TabControl`, `ListBox`, `TreeView`, `TextBox`, `Slider`)
- [ ] Implement automated UIA integration tests in `KeyClick.IntegrationTests` verifying scan + `Invoke`/`Toggle`/`Select`/`Expand`/`Focus` + fail-safes + worker kill recovery
- [ ] Run `dotnet test` and verify all unit and integration tests pass with zero warnings/errors
- [ ] Verify Framework-dependent `dotnet publish` output and confirm zero external runtime NuGet assemblies
- [ ] Document verification results and manual real-app test checklist in `docs/VERIFICATION.md`
