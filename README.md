# ScreenInk

ScreenInk is a Windows-native background tray application that allows you to instantly draw over your entire screen using global hotkeys. 
It supports multiple drawing tools (Pen, Highlighter, Arrow, Rectangle, Circle, Line) and natively handles multi-monitor setups without requiring web-based abstractions like Electron or Tauri.

## Features
- **Global Hotkeys:** Press `Ctrl + Alt + D` from anywhere to freeze the screen and start drawing.
- **Multiple Tools:** Quickly switch tools with keyboard shortcuts:
  - `P`: Pen
  - `H`: Highlighter
  - `A`: Arrow
  - `R`: Rectangle
  - `C`: Circle
  - `L`: Line
  - `E`: Eraser
- **Undo / Redo:** Full support for `Ctrl + Z` and `Ctrl + Y`.
- **Multi-Monitor:** Fully DPI-aware per-monitor overlays.
- **System Tray:** Runs silently in the background. Does not clutter up your taskbar.
- **Lightweight:** Uses native C#, WPF, and Win32 interop for maximum performance and minimal memory footprint.

## Requirements
- Windows 10/11
- .NET 8.0 SDK (for building)

## Build Instructions
1. Open PowerShell and navigate to the project directory.
2. Build the app using: `.\scripts\build.ps1`
3. Publish a self-contained `.exe` using: `.\scripts\publish.ps1`
   - The published output will be in the `publish/` folder.

## Packaging
We provide an Inno Setup script to generate an installer without requiring Admin privileges per-user.
1. Download and install [Inno Setup](https://jrsoftware.org/isinfo.php).
2. Right-click `installer\ScreenInk.iss` and select **Compile**, or open it in Inno Setup Compiler and click Compile.
3. The installer `ScreenInkSetup.exe` will be generated in `installer_output/`.

## Important Notes & Limitations
- Hardware-accelerated secure contexts (such as DRM-protected video apps, Task Manager at UAC elevated levels) may ignore the overlay entirely or prevent input capture depending on OS policies.
- Certain full-screen exclusive games may minimize when interacting with standard borderless windows. Running them in "Borderless Windowed" mode is recommended for seamless overlay drawing.
- Auto-start uses the current user's registry `Run` key, which maintains lowest privileges necessary.

## Customizing Settings
Settings are stored in `%LocalAppData%\ScreenInk\settings.json`.
You can configure hotkeys or default colors via the application Settings Window from the Tray icon or manually editing the JSON.
