# KeyClick Verification & Test Report

## 1. Automated Verification Summary

Latest verified test run (`dotnet test KeyClick.sln -c Release`):
- `KeyClick.Core.Tests`: **31 passed**, 0 failed, 0 skipped
- `KeyClick.IntegrationTests`: **1 passed**, 0 failed, 0 skipped
- Framework-dependent publish (`dotnet publish src/KeyClick.App/KeyClick.App.csproj -c Release -o publish/`): verified only `KeyClick.App`, `KeyClick.AutomationHost`, `KeyClick.Contracts`, and `KeyClick.Core` artifacts are emitted (zero external runtime NuGet DLLs, zero bundled .NET Desktop Runtime binaries).

### 1.1 Unit Tests (`tests/KeyClick.Core.Tests`)

| Test Suite | Covered Behavior |
|---|---|
| `HintGeneratorTests` | 1, 26, 27, 676, 677, and 5,000 candidates; 2-char vs 3-char transition; uniqueness; capacity overflow guard (> 17,576) |
| `HintMatcherTests` | Case-insensitive prefix filtering, exact match at hint length, mismatch error state, empty prefix reset |
| `CandidateSorterTests` | Visual row grouping within 12 px tolerance, negative multi-monitor coordinates, identical bounds tie-breaking |
| `ActionResolverTests` | ControlType + UIA Pattern matrix (`Button`, `SplitButton`, `Hyperlink`, `CheckBox`, `RadioButton`, `TabItem`, `MenuItem`, `ComboBox`, `ListItem`, `DataItem`, `TreeItem`, `Edit`, `Document`, `Slider`, `Tab`, `Custom`), exclusion of generic containers |
| `SettingsStoreTests` | First-run `settings.json` creation, malformed JSON fallback recovery, unknown key tolerance, range clamping, `HotkeyGesture` parsing |
| `SessionStateMachineTests` | Valid transitions (`Idle -> Capturing -> Scanning -> ShowingHints -> Filtering -> Executing -> Idle`), re-entrancy guards, cancellation |
| `KeyInputParserTests` | Virtual key code A-Z, `Backspace`, `Esc`, bare modifier key ignoring, `Ctrl`/`Alt`/`Win` pass-through & cancel |
| `MessageProtocolTests` | Length-prefixed JSON envelope framing round-trip and EOF handling |
| `OverlayAndFilterTests` | Negative virtual screen DIP conversion, 150% DPI scaling, badge overlap avoidance, `RuntimeId` deduplication, parent-child redundancy pruning |

### 1.2 UIA Integration Tests (`tests/KeyClick.IntegrationTests` + `tests/KeyClick.TestHarness`)

`KeyClick.TestHarness.exe` hosts standard WPF controls (`Button`, `Hyperlink`, `CheckBox`, `RadioButton`, `ComboBox`, `TabControl`, `ListBox`, `TreeView`, `TextBox`, `Slider`).
`UiaIntegrationTests` launches `KeyClick.TestHarness.exe` and `KeyClick.AutomationHost.exe` out-of-process over Named Pipes to verify:
- End-to-end UIA Control View traversal and candidate detection across all 10 control types.
- Abrupt worker termination (`KillWorker()`) followed by automatic process respawn and recovery.
- Safe failure on invalid/closed window handles (`ScanFailureReason.InvalidWindow`).
- Live semantic execution (`Invoke`, `Toggle`, etc.) when the harness holds foreground focus.

---

## 2. Manual Real-Application Verification Checklist (Windows 11 x64)

Run `KeyClick.App.exe` under standard user privileges and verify each target application in an interactive desktop session:

| Application | Verification Scenarios | Known Constraints / Notes | Status |
|---|---|---|---|
| **VS Code** | Activity Bar, Explorer items, editor tabs, Search input (`Focus`), Command Palette, Status Bar | Editor/terminal surfaces act as `Focus` targets; extension webviews depend on Chromium accessibility exposure | [ ] Manual check pending |
| **Electron Apps** | Toolbar buttons, sidebar navigation, inputs, menus | Varies by Electron/Chromium accessibility tree flags | [ ] Manual check pending |
| **Microsoft Excel** | Ribbon buttons, Name Box (`Focus`), dialogs, sheet tabs | Sheet cells are bounded by node/candidate limits (`MaxVisitedNodes=10000`, `MaxCandidates=5000`) | [ ] Manual check pending |
| **Microsoft Word** | Ribbon buttons, Find/Replace dialog, inputs | Document body acts as `Focus` target | [ ] Manual check pending |
| **Microsoft PowerPoint** | Ribbon controls, slide thumbnails/tabs, dialogs | Slide canvas items may not expose individual UIA patterns | [ ] Manual check pending |
| **Tera Term** | Menus, toolbars, setup/connection dialogs, terminal `Focus` | Terminal viewport is custom-drawn and treated as a `Focus` region | [ ] Manual check pending |
| **Chrome / Edge** | Address bar (`Focus`), browser tabs (`Select`), web links/buttons/inputs | Depends on page ARIA/accessibility tree and same-origin/iframe exposure | [ ] Manual check pending |
| **File Explorer** | Address bar, navigation pane, file/folder items, tabs, context menus | Large directories are capped at `MaxCandidates` within visible bounds | [ ] Manual check pending |

---

## 3. Non-Functional & Edge-Case Verification Checklist

| Check | Expected Behavior | Status |
|---|---|---|
| **Performance** | < 1 s scan + render on typical windows; hard cutoff at 8,000 ms by default for heavy UIA trees | [ ] Manual check pending |
| **DPI & Multi-Monitor** | Accurate badge alignment at 100%, 125%, 150%, 200% and across negative virtual screen coordinates | [ ] Unit tested; manual visual check pending |
| **IME ON/OFF** | Typing A-Z hints works while Japanese/IME composition is active | [ ] Unit tested (`KeyInputParser`); manual IME check pending |
| **Hook Isolation** | Only hint A-Z, `Backspace`, and `Esc` are suppressed during active selection; `Idle` mode passes all keys untouched | [ ] Manual check pending |
| **Focus / Window Changes** | Closing, moving, or switching away from the target window cancels selection automatically | [ ] Implemented via watchdog + pre-execution checks; manual check pending |
| **UIPI Boundary** | Targeting an elevated (Administrator) window from standard-user KeyClick fails safely with a tray warning | [ ] Implemented (`AccessDeniedOrUiPi`); manual check pending |
