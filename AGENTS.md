# ScreenInk Agent Guide

## What This Project Is
ScreenInk is a Windows-native WPF tray application for drawing, annotating, selecting, copying, pasting, and zooming over the desktop using global hotkeys. It supports multi-monitor layouts, per-monitor overlay windows, undo/redo, clipboard image paste, freeze/snapshot mode, and a live zoom mode backed by Windows Magnification APIs.

The app is intended to stay lightweight and native:
- WPF for the UI
- WinForms only where it simplifies tray, screen, clipboard, or color dialog integration
- Win32 interop for hotkeys, window styles, and magnification

## Current Behavior Summary
- Main overlay toggle hotkey: `Ctrl + Alt + D` by default.
- Settings hotkey: `Ctrl + Alt + S` by default.
- Freeze snapshot hotkey: `Ctrl + Alt + F` by default.
- `Ctrl + Alt + D` is a reactivation/focus path for editing, not a destructive close path.
- The overlay can be in live draw mode, freeze snapshot mode, neutral mode, snapshot zoom mode, or live zoom mode.
- `Esc` steps down in this order:
  - cancel inline text edit
  - exit zoom to neutral
  - clear current selection and go neutral
  - switch active tool to neutral
  - exit the overlay if already neutral
- In neutral mode, overlays are click-through so normal desktop/taskbar/tray interaction works.
- `V` is the selection tool and now supports marquee multiselect.
- `Ctrl + C` copies the current selection if one exists; otherwise it falls back to copying the composed annotated screen image.
- `Ctrl + V` pastes the current clipboard image, or pastes a copied annotation/group if one was copied from the overlay.
- Snapshot zoom uses frozen screen images.
- Live zoom uses `Magnification.dll` and should be treated as Windows-specific functionality.

## Repository Layout

### Root
- `README.md` is the user-facing project overview and build/install notes.
- `AGENTS.md` is this handoff file for future agents.
- `ScreenInk.sln` is the solution file.
- `scripts/build.ps1` builds the app.
- `scripts/publish.ps1` publishes a self-contained build.
- `installer/ScreenInk.iss` is the Inno Setup installer script.

### `src/ScreenInk`

#### App and startup
- `App.xaml` and `App.xaml.cs`
  - Application entry point
  - single-instance mutex
  - startup and shutdown wiring
  - global hotkey registration
  - tray service initialization
  - settings window singleton handling
  - theme loading

#### Overlay UI
- `OverlayWindow.xaml`
  - full-screen overlay visual tree for every monitor
  - ink canvases, selection canvas, preview canvas, HUD, and input surface
- `OverlayWindow.xaml.cs`
  - overlay window setup
  - draw mode enable/disable
  - tool mode changes
  - freeze background handling
  - per-window transform and hit-test setup
- `OverlayWindow.InputAndHud.cs`
  - pointer and keyboard input routing
  - `Esc` behavior
  - tool switching
  - zoom hotkeys and wheel handling
  - eraser, selection, text entry, spotlight, undo/redo, copy/paste, clear
- `OverlayWindow.ShapesAndSelection.cs`
  - shape drawing
  - eraser hit testing
  - marquee multiselect
  - selection move and resize
  - selection hit testing
- `OverlayWindow.TextAndState.cs`
  - inline text editor lifecycle
  - clipboard copy/paste of annotations
  - annotation cloning and application
  - undo/redo helpers for selection state
  - fade-out logic for shapes/text/ink
- `OverlayWindow.ExportAndSpotlight.cs`
  - spotlight mask rendering
  - composited export image rendering
  - snapshot capture for the current monitor

#### Services
- `Services/OverlayManager.cs`
  - owns all overlay windows
  - draw/freeze/neutral/zoom state
  - snapshot capture across monitors
  - live magnifier lifecycle
  - copy/export orchestration
  - global tool mode and layer priority coordination
- `Services/AnnotationCommandManager.cs`
  - undo/redo stack
  - annotation add/remove commands
  - ink stroke commands
  - clear-all command
  - generic delegate command for small state edits
- `Services/GlobalHotkeyService.cs`
  - registers and unregisters system-wide hotkeys
- `Services/SettingsService.cs`
  - loads and saves `%LocalAppData%\ScreenInk\settings.json`
- `Services/StartupService.cs`
  - manages launch-at-startup registry state
- `Services/TrayService.cs`
  - system tray icon and context menu
  - toggle draw mode
  - settings
  - clear annotations
  - launch-at-startup toggle
- session menu actions (save/open recent/rename/duplicate/delete)
- recents refresh wiring
- `Services/LoggingService.cs`
  - lightweight logging for startup and runtime failures
- `Services/SessionStorageService.cs`
  - session directory and manifest persistence
  - atomic writes for `session.json`
  - sidecar PNG asset management and session CRUD
- `Services/SessionInkSerializer.cs`
  - WPF ink stroke base64 serialization helpers
- `Services/SessionMonitorMatcher.cs`
  - device-name-first monitor mapping with geometry fallback

#### Models
- `Models/AppSettings.cs`
  - all persisted user preferences
  - hotkeys, colors, thickness, fade, spotlight, layer priorities, theme, tool shortcuts
- `Models/AnnotationData.cs`
  - serialized metadata for a single annotation
- `Models/SessionModels.cs`
  - session schema DTOs (`schemaVersion=1`, monitor/layer/annotation/session summary)
- `Models/Enums.cs`
  - `ToolMode`, `ZoomMode`, and fill-mode enums

#### Helpers
- `Helpers/GeometryHelper.cs`
  - shape geometry helpers
  - line/arrow geometry
  - rect normalization
  - point/rect scaling
- `Helpers/Win32.cs`
  - window style helpers
  - hotkey registration
  - mag API imports

#### Themes
- `Themes/DarkTheme.xaml`
  - true-black dark theme resources
- `Themes/LightTheme.xaml`
  - light theme resources

#### Settings UI
- `SettingsWindow.xaml`
  - settings dialog layout
  - color pickers
  - tool and global shortcut capture
  - behavior toggles
- `SettingsWindow.xaml.cs`
  - settings load/save/reset logic
  - shortcut capture logic
  - theme switching
  - color picker state

## Build And Run

### Build
- Preferred quick build from the repo root: `dotnet build .\ScreenInk.sln`
- CMD build from anywhere:
  - `cd /d G:\User\Documents\app\ScreenInk`
  - `dotnet build ScreenInk.sln`
- Scripted build from PowerShell at the repo root: `.\scripts\build.ps1`
- `dotnet build` updates the app under `src\ScreenInk\bin\...`; it does not refresh `publish\` or `dist\`.
- If you want to run the newest code immediately after a build, launch the exe from `src\ScreenInk\bin\Release\net8.0-windows\ScreenInk.exe` or `src\ScreenInk\bin\Debug\net8.0-windows\ScreenInk.exe` depending on the configuration you built.
- Only use `publish\ScreenInk.exe` or `dist\ScreenInk.exe` after running `.\scripts\publish.ps1` or an explicit packaging step.

### Publish
- Scripted publish: `.\scripts\publish.ps1`
- Published output goes under `dist\`
- Publish is framework-dependent single-file by default to keep `dist\ScreenInk.exe` small.
- The script fails if `dist\ScreenInk.exe` exceeds 20 MB.

### Installer
- Build the installer from `installer\ScreenInk.iss` with Inno Setup

### Runtime data
- Settings file: `%LocalAppData%\ScreenInk\settings.json`
- Build artifacts are in `src\ScreenInk\bin\` and `src\ScreenInk\obj\`

## Editing Rules For Future Agents

### General
- Read the relevant existing files before changing anything.
- Keep changes narrow and tied directly to the request.
- Prefer fixing the smallest subsystem that owns the behavior.
- Preserve existing patterns unless the request explicitly requires a change.
- Do not rewrite unrelated code for style reasons.
- Do not add new dependencies unless absolutely necessary and approved.
- Do not touch `bin`, `obj`, `dist`, or `publish` unless the task explicitly requires it.

### Overlay rules
- Keep related overlay logic in the existing partial file that already owns it.
- If the change affects input routing, inspect `OverlayWindow.InputAndHud.cs` first.
- If the change affects shapes, selection, or drag behavior, inspect `OverlayWindow.ShapesAndSelection.cs` first.
- If the change affects text, clipboard, undo/redo state, or annotation cloning, inspect `OverlayWindow.TextAndState.cs` first.
- If the change affects snapshot/export/spotlight rendering, inspect `OverlayWindow.ExportAndSpotlight.cs` first.
- If the change affects per-monitor or global overlay state, inspect `Services/OverlayManager.cs`.

### Settings and hotkeys
- If you add, remove, or rename a setting:
  - update `Models/AppSettings.cs`
  - update `SettingsWindow.xaml`
  - update `SettingsWindow.xaml.cs`
  - update any consumers in the overlay or services
- If you change a hotkey:
  - update the settings model
  - update the settings window shortcut capture
  - update `App.xaml.cs` registration
  - verify the overlay still reacts correctly after re-registering

### Commands and undo/redo
- Use `AnnotationCommandManager` for anything that should be undoable.
- If a new interaction mutates annotation objects, make sure undo/redo can restore the previous state.
- For multi-item edits, prefer batch commands over repeated ad hoc pushes if the interaction changes several elements together.

### Selection and copy/paste
- Current selection is multi-item aware.
- `Ctrl + C` should copy selected annotations as annotations, not as a screenshot, when a selection exists.
- `Ctrl + V` should prefer pasted annotations/group data when available, otherwise fall back to clipboard image paste.
- Keep group move/delete/copy/paste and resize rules consistent with the existing selection model.

### Zoom
- Snapshot zoom is the low-risk path and should remain the default zoom entry point.
- Live zoom is Windows-specific and should stay isolated behind `OverlayManager` and `Win32` interop.
- If you touch live zoom, verify the code still behaves sensibly when Magnification APIs are unavailable.

### Testing And Verification
- After any non-trivial change, run a build.
- Prefer a fresh build over relying on prior success.
- If the app process is running, stop it before rebuilding so the output exe is not locked.
- Verify the actual user-visible behavior when the change is input or UI related.

## Practical Workflow For A New Agent
1. Read this file.
2. Read `README.md`.
3. Inspect `App.xaml.cs`, `Services/OverlayManager.cs`, and the relevant overlay partial for the requested behavior.
4. Make the smallest targeted change.
5. Build the solution.
6. If the change affects interaction, run the app and verify the behavior.

## Notes
- The repo may contain generated artifacts and a dirty worktree.
- Do not revert user changes you did not make.
- If you find unexpected changes that conflict with your task, stop and ask instead of guessing.

## Handoff Notes For The Next Agent
- Use the absolute workspace path `G:\User\Documents\app\ScreenInk` when possible. The shell can start at `C:\`, so relative paths may resolve incorrectly unless you confirm the current location first.
- For build commands, confirm you are in the repo root before using `dotnet build` or `.\scripts\build.ps1`. The most reliable `CMD` sequence is `cd /d G:\User\Documents\app\ScreenInk` followed by `dotnet build ScreenInk.sln`.
- If the app looks like an older version after a successful build, check whether you launched `publish\ScreenInk.exe` or `dist\ScreenInk.exe` by mistake. Those folders are not updated by a normal build.
- Read only the files needed for the requested behavior. For HUD/tool UI work, the highest-value files are:
  - `src/ScreenInk/OverlayWindow.xaml`
  - `src/ScreenInk/OverlayWindow.xaml.cs`
  - `src/ScreenInk/OverlayWindow.InputAndHud.cs`
  - `src/ScreenInk/OverlayWindow.TextAndState.cs`
  - `src/ScreenInk/Services/OverlayManager.cs`
  - `src/ScreenInk/SettingsWindow.xaml`
  - `src/ScreenInk/SettingsWindow.xaml.cs`
  - `src/ScreenInk/Models/AppSettings.cs`
- Do not assume the app theme controls the tool HUD. The overlay UI now has its own theme and scale settings, and those need to be applied independently from `App.ApplyTheme`.
- If you add or rename a setting, update all four places together: `AppSettings`, `SettingsWindow.xaml`, `SettingsWindow.xaml.cs`, and the overlay/service consumer.
- If the change is UI-related, verify the exact user-visible behavior after building. Visual issues like blurry text, sizing, or visibility problems usually need an actual run-through, not just a successful compile.
- If `git` reports a dubious ownership error, prefer asking for a safe-directory exception only if you need git output for the task. Do not work around it by broadening filesystem access or changing unrelated repo ownership settings.

## Session Library V1 Lessons Learned
- Session scope intentionally excludes transient state: do not persist selection, undo/redo history, active tool, zoom, HUD state, or partial text edit state.
- Session scope intentionally includes visible output only: pen/highlighter ink, shapes, text, pasted images, layer identity/order, and style/geometry.
- Session manifests live at `%LocalAppData%\ScreenInk\sessions\<sessionId>\session.json` with sidecar assets under `%LocalAppData%\ScreenInk\sessions\<sessionId>\assets\`.
- Image refs in `session.json` must stay relative (`assets/<assetId>.png`), never absolute paths.
- Save/update must preserve unmatched monitor records from prior manifests; do not overwrite `monitors` blindly with only currently matched displays.
- Load flow should validate manifest and assets before mutating overlay state.

## Interaction Model Lessons Learned
- Treat Active/Passive/Hidden as behavior states even if represented by existing mode flags.
- Neutral/passive must coordinate logical mode and native window interactivity (`WS_EX_TRANSPARENT` click-through), not only HUD visuals.
- `Ctrl + Alt + D` should reactivate editing by restoring interactive overlay/focus and reusing existing overlay windows.
- Guard plain tool-key handling when neutral to avoid accidental tool activation while user is working in other apps.
- Keep `Esc` as progressive step-down. First `Esc` from active tool -> neutral/passive. Next `Esc` while already neutral -> step out/hide via existing draw-mode exit path.
