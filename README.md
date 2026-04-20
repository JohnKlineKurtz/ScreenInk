# ScreenInk

ScreenInk is a Windows-native background tray application for drawing, annotating, selecting, copying, pasting, and zooming over the desktop using global hotkeys.

It is built for fast screen explanations, walkthroughs, tutorials, and live presentations. The app is native WPF, multi-monitor aware, and stays lightweight without relying on Electron or a browser runtime.

## Features
- **Global hotkeys:** Open the overlay, settings, or freeze mode from anywhere.
- **Pen and highlighter:** Draw directly on the screen with configurable colors and thickness.
- **Shapes and arrows:** Add rectangles, circles, lines, and arrows.
- **Selection and editing:** Select, move, resize, and delete annotations. Multi-select is supported.
- **Text annotations:** Add editable text overlays with configurable font size and bold text.
- **Pasted image annotations:** Paste clipboard images as editable overlay annotations.
- **Copy and paste:** Copy selected annotations as annotations, or copy the composed annotated screen image when nothing is selected. Paste clipboard images or pasted annotations.
- **Undo and redo:** Use `Ctrl + Z` and `Ctrl + Y` to step backward and forward through edits.
- **Session Library v1:** Save, open recent, rename, duplicate, and delete sessions from the tray menu.
- **Session persistence fidelity:** Reopen with visible pen/highlighter ink, shapes, text, pasted images, layer ordering, and style/geometry restored.
- **Interaction state model:** `Esc` steps from active tool to passive neutral (click-through), then out of active UI on another `Esc`. `Ctrl + Alt + D` re-focuses ScreenInk for editing.
- **Snapshot and live zoom:** Freeze the screen for snapshot zoom or use Windows Magnification for live zoom.
- **Spotlight mode:** Highlight an area while dimming the rest of the screen.
- **Per-monitor overlays:** Fully DPI-aware overlay windows across multiple displays.
- **Configurable shortcuts:** Customize tool shortcuts, global hotkeys, and the tool UI hide/show shortcut in Settings.
- **Separate tool UI controls:** Adjust the tool UI theme and size independently from the main app theme.
- **System tray:** Runs silently in the background and stays out of the taskbar.
- **Lightweight native stack:** Built with C#, WPF, WinForms interop where useful, and Win32 APIs where needed.

## Requirements
- Windows 10/11
- .NET 8.0 SDK (for building)

## Build Instructions
1. Open PowerShell and navigate to the project directory.
2. Build the app using: `.\scripts\build.ps1`
3. Publish a framework-dependent single-file `.exe` using: `.\scripts\publish.ps1`
   - The published output will be in the `dist/` folder.
   - The script validates that `dist\ScreenInk.exe` is no larger than 20 MB.
4. If you want the freshest local binary after a build, run `src\ScreenInk\bin\Release\net8.0-windows\ScreenInk.exe`.

## Packaging
We provide an Inno Setup script to generate an installer without requiring Admin privileges per-user.
1. Download and install [Inno Setup](https://jrsoftware.org/isinfo.php).
2. Right-click `installer\ScreenInk.iss` and select **Compile**, or open it in Inno Setup Compiler and click Compile.
3. The installer `ScreenInkSetup.exe` will be generated in `installer_output/`.

## Important Notes & Limitations
- Hardware-accelerated secure contexts (such as DRM-protected video apps, Task Manager at UAC elevated levels) may ignore the overlay entirely or prevent input capture depending on OS policies.
- Certain full-screen exclusive games may minimize when interacting with standard borderless windows. Running them in "Borderless Windowed" mode is recommended for seamless overlay drawing.
- Auto-start uses the current user's registry `Run` key, which maintains lowest privileges necessary.
- The framework-dependent publish keeps the EXE small, but it still requires the .NET Desktop Runtime on the target machine.

## Customizing Settings
Settings are stored in `%LocalAppData%\ScreenInk\settings.json`.
You can configure hotkeys, tool styles, the tool UI theme/size, fade settings, spotlight behavior, and default colors via the application Settings Window from the Tray icon or manually editing the JSON.
