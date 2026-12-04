# KeyClick (Windows UI Hint Selector) Specification

- Document Version: 1.1
- Created: 2026-12-03
- Updated: 2026-12-04
- Target OS: Windows 11 x64
- Product Name: KeyClick
- Status: Basic & Implementation Design

---

## 1. Purpose

KeyClick detects interactive UI elements inside the active window on Windows 11 and renders 2- to 3-letter alphabetic hint labels over them. When the user types a hint on the keyboard, KeyClick executes the appropriate Windows UI Automation (UIA) action on the corresponding UI element.

The goal is to reduce switching between keyboard and mouse and enable keyboard-centric operation across VS Code, Electron applications, Microsoft Office, Tera Term, web browsers, and Windows File Explorer.

Rather than relying on OCR or image-based button recognition, KeyClick uses Windows UI Automation (UIA) as its primary detection and interaction mechanism. While UIA provides unified access across multiple Windows UI frameworks, actual coverage depends on each application's UIA Provider implementation; therefore, KeyClick does not guarantee operation on every application or every custom control.

## 2. Assumptions and Initial Fixed Specifications

The following baseline specifications govern the initial version:

| Item | Initial Specification |
|---|---|
| Startup mode | Resident tray application; exit and settings accessible from the notification area (system tray) |
| Activation shortcut | `Ctrl + Shift + Space` (configurable via settings UI or `settings.json`) |
| Target scope | Single foreground window active when the activation shortcut is pressed |
| Target applications | VS Code, Electron apps, Office desktop apps, Tera Term, Chrome/Edge browsers, File Explorer |
| UI element detection | UI Automation Control View |
| Target elements | Elements exposing supported UIA interaction patterns, plus keyboard-focusable input/selection controls |
| Hint characters | ASCII letters only (`A-Z`). 2 characters normally; 3 characters when candidates exceed 676 |
| Hint input | Case-insensitive alphabetic keystrokes based on virtual key codes |
| UIA actions | `Invoke`, `Toggle`, `Select`, `Expand`, `Focus`; context menus use right-click input at a UIA clickable point |
| Context-menu mode key | `Tab` by default; configurable to `F2`–`F12` |
| Input fields | Moves focus to the target element; the user then types text directly |
| Coordinate clicking | Left-click and drag are not implemented; context-menu mode briefly moves the cursor to a UIA clickable point to send a right-click, then restores it |
| OCR / image recognition | Not implemented in the initial version |
| Drag operations | Out of scope |
| Privileges | Runs under standard user privileges; no automatic elevation |
| Network | No external network communication |
| Distribution | Framework-dependent deployment requiring .NET Desktop Runtime installed separately |

### 2.1 Meaning of "Click"

KeyClick performs semantic UIA operations rather than synthesizing physical mouse clicks whenever possible:

- Buttons and hyperlinks: `InvokePattern.Invoke()`
- Checkboxes: `TogglePattern.Toggle()`
- Radio buttons, tabs, and list/data/tree items: `SelectionItemPattern.Select()`
- Menus and combo boxes: `ExpandCollapsePattern.Expand()` (or `Invoke` / `Focus` per control rules)
- Text inputs and editors: `AutomationElement.SetFocus()`
- Context menu: sends a right-button input at the element's UIA-provided clickable point, then restores the prior cursor position. This is the only synthesized mouse input.

Controls that look clickable visually but do not expose a supported UIA pattern or focusable input role are intentionally excluded. Context-menu invocation requires a UIA clickable point and may vary by application's UIA provider.

## 3. Scope and Non-Scope

### 3.1 In Scope

- Traverse the UIA Control View tree of the active foreground window.
- Filter visible, enabled, and actionable or focusable elements within the target window bounds.
- Render hint overlays aligned with each element's `BoundingRectangle`.
- Execute UIA patterns or focus calls from typed hint labels.
- Isolate UIA calls and overlay rendering in separate processes/threads.
- Fail safely when UIA providers become unavailable, unresponsive, or restricted by privilege boundaries.

### 3.2 Out of Scope (Initial Version)

- OCR or image-based detection of custom-drawn buttons
- Coordinate-based left click or drag
- Simultaneous hint overlays across multiple windows or the entire desktop
- Automatic scrolling to off-screen or scrolled-out elements
- Secure Desktop, UAC prompts, and lock screen
- Applications running in another user session
- Applications running at a higher integrity level (elevated/admin) when KeyClick runs as a standard user
- Indexing massive numbers of individual cells/characters/slides inside Office documents
- Selecting individual lines or characters inside a terminal buffer

## 4. Technology Stack

### 4.1 Selected Stack

| Category | Technology | Purpose / Rationale | License Policy |
|---|---|---|---|
| Language | C# | Strong interop with Win32, UIA, and async IPC | Subject to .NET SDK terms |
| Runtime | .NET 10 LTS | Long-term support and stability (supported through Nov 2028) | Subject to .NET Library License for Windows |
| UI | WPF | Transparent click-through overlay, Per-Monitor DPI support, settings dialog | WPF source is MIT; Windows binary distribution terms noted in Section 5 |
| UI Detection | Windows UI Automation | Element enumeration, pattern lookup, semantic actions | Built-in Windows API; no external UIA wrapper |
| OS Integration | Win32 API (P/Invoke) | Global hotkey, low-level keyboard hook, window/DPI queries, system tray (`Shell_NotifyIconW`) | Windows API; zero additional NuGet packages |
| IPC | Named Pipes | Local IPC between `KeyClick.App` and `KeyClick.AutomationHost` | .NET standard library |
| Configuration | JSON (`System.Text.Json`) | Persistent user settings | .NET standard library |
| Testing | MSTest | Unit and UIA integration tests (dev/test only, not redistributed) | MIT License |
| Build | .NET SDK 10.x / `dotnet` CLI | Build, test, and publish | Official Microsoft SDK |

### 4.2 Project Configuration Policy

Both executable processes target Windows-specific .NET 10 (`net10.0-windows`, x64):

```xml
<PropertyGroup>
  <TargetFramework>net10.0-windows</TargetFramework>
  <UseWPF>true</UseWPF>
  <PlatformTarget>x64</PlatformTarget>
  <Nullable>enable</Nullable>
  <ImplicitUsings>enable</ImplicitUsings>
  <SelfContained>false</SelfContained>
  <PublishTrimmed>false</PublishTrimmed>
</PropertyGroup>
```

Pure domain logic (`KeyClick.Contracts` and `KeyClick.Core`) targets `net10.0` (with `x64` / `Nullable` / `ImplicitUsings`) so it remains decoupled from WPF/Win32 UI dependencies and is straightforward to unit test and extend.

- `SelfContained=false`: Do not bundle .NET Desktop Runtime binaries with KeyClick.
- `PublishTrimmed=false`: Avoid trimming issues with WPF/UIA/COM interop.
- **Runtime external NuGet dependencies: 0.** All UIA, input hooks, rendering, tray icon, and IPC use .NET and Windows standard APIs.

### 4.3 Excluded Libraries (Initial Version)

| Library / Technology | Reason for Exclusion |
|---|---|
| FlaUI | MIT-licensed, but built-in .NET UIA APIs suffice while keeping dependencies at zero |
| Tesseract / OCR | Out of scope for initial version; extra accuracy/data/license footprint |
| OpenCV | Out of scope (no image recognition) |
| AutoHotkey | Avoids secondary runtime/script engines |
| Commercial UIA SDKs | Avoids paid licenses and proprietary runtimes |
| WebView2 / Browser Extensions | Unified Windows UIA approach instead of browser-specific DOM bridges |

## 5. Licensing and Commercial Use Policy

### 5.1 Policy

- No paid/commercial third-party SDKs.
- No copyleft libraries (GPL, AGPL, SSPL, etc.).
- Zero external NuGet dependencies in runtime application projects.
- Test-only NuGet dependencies restricted to MIT-licensed MSTest packages (`Microsoft.NET.Test.Sdk`, `MSTest.TestAdapter`, `MSTest.TestFramework`).
- Package versions are locked via `packages.lock.json` (`RestorePackagesWithLockFile=true`), with transitive dependencies tracked.
- Framework-dependent distribution so end users install Microsoft's official .NET Desktop Runtime separately.

### 5.2 Important Licensing Notes

While KeyClick's own source code is licensed under the **MIT License**, Windows .NET runtime/WPF redistributables include components under Microsoft's `.NET Library License` and Windows SDK terms (e.g., `D3DCompiler_47_cor3.dll`). Distributing KeyClick as framework-dependent avoids redistributing the .NET runtime binaries directly. Organizations requiring strictly OSI-approved runtimes should verify internal compliance policies regarding the .NET Desktop Runtime prerequisite.

### 5.3 License Management Artifacts

The repository includes:

- `LICENSE`: MIT License applied to KeyClick source code.
- `THIRD-PARTY-NOTICES.md`: Component and license notices.
- `DEPENDENCIES.md`: Runtime prerequisites, NuGet test dependencies, versions, licenses, and distribution status.
- `packages.lock.json`: Locked NuGet dependency graphs per test project.

## 6. System Architecture

### 6.1 Process Architecture

UIA calls are isolated from the WPF UI thread in a dedicated out-of-process worker (`KeyClick.AutomationHost.exe`) running an MTA thread, following Microsoft's UIA threading guidance and preventing hung UIA providers from freezing the main app or keyboard hook.

```mermaid
flowchart TB
    subgraph Main[KeyClick.App.exe]
      A[Session Controller]
      B[Global Hotkey / Keyboard Hook]
      C[WPF Overlay]
      D[Hint Matcher]
      E[Tray / Settings]
      A --- B
      A --- C
      A --- D
      A --- E
    end
    subgraph Worker[KeyClick.AutomationHost.exe]
      F[UIA MTA Worker Thread]
      G[Window Resolver]
      H[Element Scanner]
      I[Action Resolver / Executor]
      F --- G
      F --- H
      F --- I
    end
    A <-->|Named Pipe / JSON DTO| F
    J[Foreground Application] <-->|Windows UIA COM| G
    J <-->|Windows UIA COM| H
    J <-->|Windows UIA COM| I
```

### 6.2 Process Responsibilities

**`KeyClick.App.exe`**

- Single-instance resident execution (`Mutex`)
- Global hotkey registration (`RegisterHotKey`)
- Low-level keyboard hook (`WH_KEYBOARD_LL`) active only during hint selection
- Hint label generation, sorting, and prefix matching
- Transparent, click-through, non-activating WPF overlay rendering
- Named Pipe client lifecycle, timeout enforcement, and worker crash/hang recovery
- System tray icon, context menu, WPF settings dialog, and `settings.json` management
- Session state machine, idle timeout, and cancellation

**`KeyClick.AutomationHost.exe`**

- Target HWND, PID, and window bounds validation
- UIA root element acquisition and Control View traversal with depth/node limits
- Candidate filtering and deduplication
- Action resolution from `ControlType` and supported UIA patterns
- Ephemeral session mapping between `CandidateId` and `AutomationElement`
- Pre-execution re-validation and UIA pattern/focus invocation

`AutomationElement` COM objects never cross process boundaries; only serializable DTOs (`CandidateDto`, `ScanResult`, `ExecuteResult`, etc.) are exchanged over IPC.

### 6.3 IPC

- Transport: Windows Named Pipes (`NamedPipeServerStream` / `NamedPipeClientStream`), scoped to the current user (`CurrentUserOnly`).
- Protocol: Length-prefixed (4-byte little-endian int32) UTF-8 JSON messages with a strict maximum frame size limit (e.g., 8 MB).
- Lifecycle: `KeyClick.App` spawns `KeyClick.AutomationHost` with a unique per-instance pipe name and parent-process monitoring. If a scan or execution request exceeds its timeout, `KeyClick.App` kills and restarts the worker process cleanly rather than attempting to cancel a blocked COM call.

## 7. Module Design

```text
src/
  KeyClick.Contracts/
    Ipc/
      IpcEnvelope.cs
      MessageProtocol.cs
      ScanRequest.cs
      ScanResult.cs
      ExecuteRequest.cs
      ExecuteResult.cs
      ClearSessionRequest.cs
      PingRequest.cs
    Models/
      CandidateDto.cs
      ScreenRect.cs
      UiaActionKind.cs
      ScanFailureReason.cs
      ExecuteFailureReason.cs

  KeyClick.Core/
    Configuration/
      AppSettings.cs
      SettingsStore.cs
      SettingsValidator.cs
      HotkeyGesture.cs
    Hint/
      IHintGenerator.cs
      HintGenerator.cs
      IHintMatcher.cs
      HintMatcher.cs
      ICandidateSorter.cs
      CandidateSorter.cs
      HintMatchResult.cs
    Input/
      IKeyInputParser.cs
      KeyInputParser.cs
      KeyAction.cs
    Session/
      SessionState.cs
      SelectionSession.cs
      SessionStateMachine.cs

  KeyClick.AutomationHost/
    Program.cs
    Ipc/
      PipeServer.cs
    Uia/
      IUiaWorker.cs
      UiaWorker.cs
      IWindowResolver.cs
      WindowResolver.cs
      IElementScanner.cs
      ElementScanner.cs
      ICandidateFilter.cs
      CandidateFilter.cs
      IActionResolver.cs
      ActionResolver.cs
      IElementExecutor.cs
      ElementExecutor.cs
      ElementHandleStore.cs

  KeyClick.App/
    App.xaml
    App.xaml.cs
    Ipc/
      IAutomationHostClient.cs
      NamedPipeAutomationClient.cs
    Session/
      SessionController.cs
    Input/
      InputThreadHost.cs
      HotkeyManager.cs
      KeyboardHookHost.cs
    Overlay/
      OverlayWindow.xaml
      OverlayWindow.xaml.cs
      OverlayRenderer.cs
      OverlayPositioner.cs
    Tray/
      TrayIconManager.cs
      TrayMenu.cs
    Settings/
      SettingsWindow.xaml
      SettingsWindow.xaml.cs
      StartupRegistration.cs
    Interop/
      User32.cs
      Shell32.cs
      Kernel32.cs
      NativeMethods.cs

tests/
  KeyClick.Core.Tests/
  KeyClick.TestHarness/
  KeyClick.IntegrationTests/
```

## 8. UI Element Detection and Candidate Filtering

### 8.1 Target Window

When the activation hotkey is pressed:

1. Capture `GetForegroundWindow()`, process ID (`GetWindowThreadProcessId`), and window rectangle (`DwmGetWindowAttribute` `DWMWA_EXTENDED_FRAME_BOUNDS` with `GetWindowRect` fallback).
2. Ignore KeyClick's own windows or invalid/minimized windows.
3. Cancel the active selection session automatically if the foreground window changes or is closed during selection.
4. Separate independent popups/dialogs not hosted under the target HWND tree require re-triggering the hotkey once focused in the initial version.

### 8.2 UIA Tree Traversal

- Root: `AutomationElement.FromHandle(hwnd)`
- Walker: `TreeWalker.ControlViewWalker` (no full Raw View scan)
- Execution: Dedicated STA/MTA? Dedicated **MTA** thread in `KeyClick.AutomationHost`
- Exception isolation: Catch `ElementNotAvailableException`, `COMException`, and `UnauthorizedAccessException` per node so traversal continues safely.

Initial traversal limits:

| Parameter | Default |
|---|---:|
| Max traversal depth | 64 |
| Max visited nodes | 10,000 |
| Max candidates | 5,000 |
| UIA scan timeout | 8,000 ms |

### 8.3 Candidate Extraction Criteria

An element becomes a candidate if all of the following hold:

- `IsControlElement == true`
- `IsEnabled == true`
- `IsOffscreen == false`
- `BoundingRectangle` is finite, non-empty (`Width > 0 && Height > 0`)
- `BoundingRectangle` intersects the target window's visible rectangle
- And either:
  - It exposes a supported interaction pattern per control rules, OR
  - It is a recognized focusable/input `ControlType` with `IsKeyboardFocusable == true`.

Generic containers (`Pane`, `Group`, `Window`, `ScrollBar`, etc.) are not promoted unconditionally.

### 8.4 ControlType and Action Resolution

| ControlType | Preferred Action | Notes |
|---|---|---|
| `Button` | `Invoke` | Standard push buttons |
| `Hyperlink` | `Invoke` | Links |
| `CheckBox` | `Toggle` | Uses `TogglePattern.Toggle()` |
| `RadioButton` | `Select` | Uses `SelectionItemPattern.Select()` |
| `TabItem` | `Select` | Tab selection |
| `MenuItem` | `Expand` or `Invoke` | `Expand` if expandable and collapsed; otherwise `Invoke` |
| `ComboBox` | `Expand` or `Focus` | `Focus` if editable (`ValuePattern` present & not read-only) or non-expandable; otherwise `Expand` |
| `ListItem` | `Select` | If `Invoke` is also available, the hint prompts for Select (`S`) or Open (`O`) |
| `DataItem` | `Select` | If `Invoke` is also available, the hint prompts for Select (`S`) or Open (`O`) |
| `TreeItem` | `Select` | Selects without auto-expanding; if `Invoke` is also available, the hint prompts for Select (`S`) or Open (`O`) |
| `Edit` | `Focus` | Text inputs |
| `Document` | `Focus` | Document/editor surfaces |
| `Slider` | `Focus` | Focuses control for arrow-key adjustment |
| `Tab` | `Focus` | Child `TabItem` elements are preferred candidates |
| Other | Pattern-driven if unambiguous | Unsupported or ambiguous controls are excluded |

When `ControlType` rules and available patterns conflict, `ControlType` rules take precedence. If a list/data/tree item supports both `Select` and `Invoke`, its hint asks the user to choose one; otherwise it binds to one resolved action. Context-menu mode is toggled separately and invokes a right-click.

### 8.5 Deduplication

- Deduplicate by UIA `RuntimeId` when available.
- When `RuntimeId` is unavailable or empty, fall back to a composite key of `ControlType`, rounded `BoundingRectangle`, and `AutomationId`.
- Do not discard distinct elements merely because their bounding boxes overlap.
- When a parent and child share nearly identical bounds and the same resolved action, prefer the more specific child element.
- Elements with an empty `Name` remain eligible if actionable/focusable.

## 9. Hint Generation and Input

### 9.1 Alphabet

Default alphabet:

```text
ASDFGHJKLQWERTYUIOPZXCVBNM
```

Contains 26 unique uppercase ASCII letters (`A-Z`). Input relies on virtual key codes (`VK_A`..`VK_Z`), independent of IME composition.

### 9.2 Hint Length

| Candidate Count | Hint Length |
|---:|---:|
| 1 – 676 | 2 characters |
| 677 – 17,576 | 3 characters |
| > 17,576 | Error (exceeds max capacity) |

All hints in a session share the same fixed length to prevent prefix collisions (e.g., `A` vs `AA`). Default `MaxCandidates` is 5,000.

### 9.3 Ordering

- Sort candidates top-to-bottom (Y primary), left-to-right (X secondary).
- Group rows using a configurable/fixed Y-tolerance (e.g., 12 px) so slightly misaligned controls on the same visual toolbar line read left-to-right.
- Assign labels deterministically after sorting; labels never change mid-session.

### 9.4 Input State Machine

- Prefix character: Highlights matching prefix candidates and fades/hides non-matching candidates.
- Full hint length reached: Executes matching candidate if found; otherwise marks error briefly and resets typed prefix.
- `Backspace`: Removes the last typed hint character.
- When a list/data/tree item supports both Select and Invoke, entering its complete hint prompts for `S` (Select) or `O` (Open via UIA `Invoke`, not a physical double-click). `Backspace` returns to the hint list.
- Configured context-menu mode key (default `Tab`): Toggles context-menu mode without ending the selection session. Entering a hint then sends a right-click to the element's UIA clickable point and restores the cursor. Start a new hint session to select an item in the opened menu.
- Activation hotkey while hints are displayed: Toggles continuous selection mode. In continuous mode, a successful non-Focus action immediately starts a new scan of the current foreground window. Press the activation hotkey again to stop; `Esc` cancels the session and stops continuous mode.
- Continuous mode stops after a Focus action, an unsuccessful action, a scan failure, or a scan with no candidates. Focus actions leave the target ready for typing, without immediately reinstalling the selection hook.
- `Esc`: Cancels the selection session and suppresses the `Esc` key event.
- Non-hint keys or modified shortcuts (`Ctrl`, `Alt`, `Win` held): Cancels the selection session and lets the key pass through to the foreground application.

## 10. Keyboard Input Handling

### 10.1 Idle / Global Hotkey

- Register global hotkey (default `Ctrl + Shift + Space`) on a dedicated input thread with its own Win32 message loop (`GetMessage` / `DispatchMessage`), separate from the WPF render thread.
- Use `MOD_NOREPEAT` to prevent repeated triggers while keys are held.
- If `RegisterHotKey` fails (conflict with another app), show a notification balloon/alert from the tray icon and guide the user to change the shortcut in settings.

### 10.2 Selection Mode Hook

- Install `WH_KEYBOARD_LL` only while a selection session is active (`ShowingHints` / `Filtering`).
- Keep `LowLevelKeyboardProc` minimal: no UIA, IPC, file I/O, or WPF calls inside the hook callback. Enqueue/dispatch state updates to the controller/WPF dispatcher and return immediately.
- Suppress both `WM_KEYDOWN`/`WM_SYSKEYDOWN` and matching `WM_KEYUP`/`WM_SYSKEYUP` for consumed hint keys, `Backspace`, `Esc`, and the configured context-menu mode key so the target app receives neither press nor orphan release events.
- While the selection hook is active, do not interpret the registered activation hotkey as a pass-through shortcut; deliver its registered-hotkey event to the session controller so it can toggle continuous mode.
- Pass through non-hint keys and modified shortcuts after triggering session cancellation.
- Monitor hook health and provide deterministic teardown on cancel, timeout, or focus loss.

### 10.3 IME Independence

Virtual key codes (`0x41`–`0x5A`) are evaluated directly, so hints work reliably even when an IME (e.g., Japanese Microsoft IME) is active.

## 11. Overlay Design

### 11.1 Window Properties

- Transparent WPF window (`AllowsTransparency="True"`, `WindowStyle="None"`, `Background="Transparent"`)
- `Topmost="True"`, `ShowActivated="False"`, `ShowInTaskbar="False"`, `IsHitTestVisible="False"`
- Win32 extended styles: `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`
- Bounds aligned to the target foreground window rectangle.

### 11.2 Rendering

- Draw compact, high-contrast hint badges anchored near each element's top-left corner.
- Apply collision avoidance (`OverlayPositioner`) to nudge overlapping badges locally and clamp badges inside the overlay bounds.
- Visually distinguish the typed prefix from remaining characters (e.g., highlighted prefix vs. remaining suffix).
- Optionally display `ControlType` in debug mode when `ShowControlTypeInDebug` is enabled.

### 11.3 DPI and Multi-Monitor Support

- Application manifest specifies `PerMonitorV2` DPI awareness.
- Convert UIA physical screen pixels (`BoundingRectangle`) to WPF device-independent pixels (DIPs) using the overlay window's `PresentationSource.CompositionTarget.TransformFromDevice` (and monitor DPI queries where needed).
- Support negative virtual screen coordinates (monitors positioned left of or above the primary display).
- Cancel the active session cleanly if target window bounds, foreground HWND, or DPI changes mid-session.

## 12. Execution and Safety

### 12.1 Execution Sequence

1. Close/hide the overlay window.
2. Uninstall the low-level keyboard hook.
3. Send `ExecuteRequest` (`SessionId`, `CandidateId`, `ExpectedHwnd`, `ExpectedPid`) to `KeyClick.AutomationHost`.
4. Worker validates session ID, target HWND foreground/liveness, PID match, `AutomationElement` availability, `IsEnabled`, and pattern availability.
5. Worker executes the resolved UIA action or `SetFocus()`. Context-menu actions send a right-click at the element's UIA clickable point and restore the cursor; the worker rejects the action if no clickable point is available.
6. Worker returns `ExecuteResult` to `KeyClick.App`.
7. `KeyClick.App` returns to `Idle`.

### 12.2 Fail-Safes

Execution is aborted without side effects if:

- The target window closed or its PID changed.
- Foreground window changed away from the target HWND.
- `AutomationElement` threw `ElementNotAvailableException` or became disabled.
- The expected UIA pattern is no longer available.
- `CandidateId` does not belong to the active worker session.
- Worker call times out (worker is terminated and respawned; operation is never blindly retried).

### 12.3 Privilege Boundary

Under UIPI, a standard-user KeyClick instance cannot send UIA input/actions to elevated (admin) windows. KeyClick detects access-denied/UIPI failures and reports them safely without auto-elevating.

## 13. Session State Transitions

```mermaid
stateDiagram-v2
  [*] --> Idle
  Idle --> Capturing: Global Hotkey
  Capturing --> Scanning: HWND captured
  Scanning --> ShowingHints: Scan success
  Scanning --> Idle: No candidate / timeout / error
  ShowingHints --> Filtering: Alphabet key
  Filtering --> Filtering: Valid prefix
  Filtering --> ChoosingAction: Complete hint has Select and Invoke
  ChoosingAction --> Executing: S / O
  ChoosingAction --> ShowingHints: Backspace
  ShowingHints --> ShowingHints: Context-menu mode key toggles mode
  Filtering --> Filtering: Context-menu mode key toggles mode
  ShowingHints --> ShowingHints: Activation hotkey toggles continuous mode
  Filtering --> Filtering: Activation hotkey toggles continuous mode
  ChoosingAction --> ChoosingAction: Activation hotkey toggles continuous mode
  Filtering --> Executing: Complete hint in context-menu mode
  Filtering --> Executing: Complete label
  Filtering --> ShowingHints: Invalid prefix / Backspace
  ShowingHints --> Cancelling: Esc / focus changed / timeout
  Filtering --> Cancelling: Esc / focus changed / timeout
  Executing --> Idle: Success / failure
  Cancelling --> Idle: Cleanup
```

## 14. Target Application Verification Plan

| Application | Primary Verification Targets | Expected Constraints |
|---|---|---|
| VS Code | Activity Bar, Explorer items, tabs, search box, command palette, status bar | Editor/terminal surfaces act as `Focus` targets; extension UIs vary |
| Electron apps | Toolbars, sidebars, inputs, menus | Depends on Chromium/Electron accessibility tree exposure |
| Office | Ribbon controls, quick access, dialogs, inputs, sheet/slide tabs | Large document/grid interiors capped by node/candidate limits |
| Tera Term | Menus, toolbars, configuration/connection dialogs | Terminal canvas acts as `Focus` target; custom controls depend on UIA |
| Chrome / Edge | Browser chrome, address bar, tabs, web links/inputs/buttons | Depends on page accessibility tree and iframes |
| File Explorer | Address bar, navigation pane, file/folder items, tabs, context menus | Large directories capped by candidate limit and viewport intersection |

## 15. Test Plan

### 15.1 Unit Tests (`KeyClick.Core.Tests`)

- `HintGenerator`: 1, 26, 27, 676, 677, 5,000 candidates; uniqueness, fixed length, alphabet validation
- `HintMatcher`: exact match, prefix filtering, mismatch, backspace, case-insensitivity
- `CandidateSorter`: same row, near-row tolerance, negative coordinates, identical coordinates
- `ActionResolver`: ControlType + pattern matrix resolution
- `SettingsStore` & `SettingsValidator`: initial creation, invalid JSON recovery, unknown properties, out-of-range clamping, hotkey parsing
- `SessionStateMachine`: valid transitions, cancellation, timeout, re-entrancy guards

### 15.2 UIA Integration Tests (`KeyClick.TestHarness` + `KeyClick.IntegrationTests`)

A dedicated WPF test harness window hosting `Button`, `Hyperlink`, `CheckBox`, `RadioButton`, `ComboBox`, `TabControl`, `ListBox`, `TreeView`, `TextBox`, and `Slider`. Automated integration tests verify end-to-end UIA scanning via `KeyClick.AutomationHost` and execution of `Invoke`, `Toggle`, `Select`, `Expand`, and `Focus`.

### 15.3 Real-Application & Non-Functional Verification

Verification checklists and observed limitations are documented in `docs/VERIFICATION.md` for VS Code, Electron, Excel/Word/PowerPoint, Tera Term, Chrome/Edge, and File Explorer, along with DPI, multi-monitor, IME, hook isolation, and worker recovery checks.

## 16. Non-Functional Requirements

- **Responsiveness**: Target under 1 second from hotkey to overlay display on typical business apps; hard scan cutoff at 8 seconds by default.
- **Stability**: UIA provider hangs or crashes in `KeyClick.AutomationHost` never freeze `KeyClick.App`.
- **Safety**: Never execute an action on mismatched HWND, PID, disabled element, or missing pattern.
- **CPU**: Zero polling when `Idle`.
- **Memory**: Release candidates, `AutomationElement` references, and session handles at the end of every session.
- **Privacy**: No external telemetry; no element names, screenshots, or typed text logged by default.

## 17. Configuration (`settings.json`)

Default settings stored under `%LocalAppData%\KeyClick\settings.json`:

```json
{
  "Hotkey": "Ctrl+Shift+Space",
  "HintAlphabet": "ASDFGHJKLQWERTYUIOPZXCVBNM",
  "DefaultHintLength": 2,
  "MaxCandidates": 5000,
  "ScanTimeoutMilliseconds": 8000,
  "SessionIdleTimeoutSeconds": 15,
  "ShowControlTypeInDebug": false,
  "StartWithWindows": false
}
```

Users can edit settings via:
1. The **Settings...** WPF dialog in the system tray context menu, or
2. **Open settings.json** + **Reload settings** in the system tray context menu.

Invalid or out-of-range values automatically fall back to validated defaults.

## 18. Acceptance Criteria

1. Runs as a resident tray application under standard user privileges on Windows 11 x64.
2. `Ctrl + Shift + Space` targets the active foreground window.
3. Displays hint labels over major UIA actionable elements and input fields.
4. Typing a 2–3 letter hint executes the corresponding UIA operation.
5. Selecting an input field focuses it so the user can type immediately.
6. `Esc` cancels immediately.
7. Outside selection mode, normal keyboard input is completely unaffected.
8. UIA worker stalls or crashes do not hang `KeyClick.App`.
9. Real-app verification results and known limitations are documented.
10. Zero runtime external NuGet dependencies in application projects.
11. Framework-dependent distribution with runtime prerequisites and licenses documented.
12. All test/build NuGet dependencies are MIT-licensed and recorded in `DEPENDENCIES.md`, `THIRD-PARTY-NOTICES.md`, and `packages.lock.json`.
