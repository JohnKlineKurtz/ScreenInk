# Session Library V1 Design

## Goal

Build the first stable Session Library slice for ScreenInk: users can save the current annotations as a named session, reopen recent sessions, rename sessions, duplicate sessions, and delete sessions. A reopened session must restore every visible annotation type supported by the app today: pen strokes, highlighter strokes, shapes, text, and pasted images.

## Scope

Included in this slice:

- Save current work as a named session.
- Load an existing session.
- Open recent sessions from the tray.
- Rename a session.
- Duplicate a session.
- Delete a session.
- Preserve all visible annotation types:
  - pen strokes
  - highlighter strokes
  - rectangles
  - circles
  - lines
  - arrows
  - text annotations
  - pasted images
- Preserve enough ordering and style data to restore the same visible result on reopen.
- Store sessions locally under `%LocalAppData%\ScreenInk\sessions`.
- Use one directory per session.
- Include `schemaVersion` in `session.json`.
- Store pasted images as sidecar PNG assets for v1.
- Save `session.json` atomically.
- Include monitor fallback metadata beyond device names.

Excluded from this slice:

- Selection state.
- Undo and redo history.
- Active tool.
- Zoom state.
- HUD visibility/state.
- Partial text edit state.
- Freeze/live snapshot state.
- Favorites, tags, search, and thumbnails.
- A large Session Library window.
- Autosave and crash recovery.
- Multi-step lesson pages.
- PDF/export pack work.

## User Experience

The first UI is tray-first and intentionally small.

The tray menu adds a `Sessions` submenu containing:

- `Save Session...`
- `Open Recent`
- `Rename Current Session...`
- `Duplicate Current Session...`
- `Delete Current Session...`

`Save Session...` prompts for a session name. Saving creates a new session unless a current session is already loaded; if a current session is loaded, saving updates that session. To avoid accidental overwrite ambiguity, the prompt title and default name should make the target clear.

`Open Recent` shows the most recently updated sessions, ordered newest first. Selecting a session clears current annotations and loads that session. If unsaved in-memory work exists, this v1 design does not add a full dirty-state workflow; the command may proceed directly after the user explicitly chooses a session. Autosave/recovery is a later phase.

`Rename Current Session...` prompts for a new display name and updates metadata only.

`Duplicate Current Session...` creates a new session directory with a new ID, copies session data and assets, changes metadata timestamps, appends `Copy` to the display name, and makes the duplicate the current session.

`Delete Current Session...` asks for confirmation, deletes the current session directory, clears the current session reference, and leaves currently visible annotations alone. Deleting a session removes saved data; it does not act as `Clear Annotations`.

## Storage Layout

All v1 session data lives under:

```text
%LocalAppData%\ScreenInk\sessions
```

Each session uses one directory:

```text
%LocalAppData%\ScreenInk\sessions\<sessionId>\
  session.json
  assets\
    <assetId>.png
```

`sessionId` is a generated stable identifier, such as a lowercase `Guid` in `N` format. It is not derived from the user-facing name, so rename operations do not move directories.

## Session JSON

`session.json` is the authoritative session manifest.

Top-level shape:

```json
{
  "schemaVersion": 1,
  "id": "9fd7ec7f3c1144bd8943410d9d8a764f",
  "name": "Demo walkthrough",
  "createdUtc": "2026-04-20T12:00:00Z",
  "updatedUtc": "2026-04-20T12:10:00Z",
  "monitors": [
    {
      "deviceName": "\\\\.\\DISPLAY1",
      "bounds": { "x": 0, "y": 0, "width": 1920, "height": 1080 },
      "workingArea": { "x": 0, "y": 0, "width": 1920, "height": 1040 },
      "primary": true,
      "dpiScaleX": 1.0,
      "dpiScaleY": 1.0,
      "layers": {
        "penInkBase64": "...",
        "highlighterInkBase64": "...",
        "annotations": []
      }
    }
  ]
}
```

`schemaVersion` is required. V1 reads only schema version `1`. If a future file has a higher schema version, the app should show a clear error and avoid corrupting or rewriting it.

Monitor metadata includes both the current WPF/WinForms device name and fallback matching data:

- device name
- full screen bounds
- working area
- primary flag
- DPI scale values when available

On load, ScreenInk first matches by device name. If no device-name match exists, it falls back to the best monitor with matching resolution and closest bounds. If no suitable monitor exists, the saved monitor data is skipped for display but preserved on disk until the user saves again. Saving after loading on a different monitor setup writes the currently visible monitor state as the new authoritative state for that session.

## Annotation Data

V1 stores visible object annotations in render order per monitor. The app already has per-tool layers and layer priorities; restoring the same visible result requires both layer identity and child order within each layer. Session annotation entries therefore include:

- `tool`
- `layer`
- `order`
- geometry fields already represented by `AnnotationData`
- stroke color
- fill color
- stroke thickness
- fill mode
- text content
- text font size
- text bold flag
- pasted-image asset ID when applicable

Example object annotation:

```json
{
  "tool": "Rectangle",
  "layer": "Rectangle",
  "order": 0,
  "bounds": { "x": 120, "y": 90, "width": 320, "height": 180 },
  "start": { "x": 0, "y": 0 },
  "end": { "x": 0, "y": 0 },
  "text": "",
  "fontSize": 0,
  "isBold": false,
  "strokeColorHex": "#FF1E90FF",
  "fillColorHex": "#4000BFFF",
  "strokeThickness": 4,
  "fillMode": "OutlineOnly",
  "assetId": null
}
```

Pasted images are always saved as sidecar PNGs in `assets`. The session JSON references them by `assetId`, not by absolute path. This keeps session directories movable and avoids mixed inline/sidecar rules.

## Ink Persistence

Pen and highlighter annotations are stored as WPF ink payloads per monitor and per ink layer:

- `penInkBase64`
- `highlighterInkBase64`

The payload is created from the layer `StrokeCollection` using WPF ink serialization into a byte array, then base64 encoded for JSON storage. On load, the byte array is decoded into a `StrokeCollection` and assigned to the correct `InkCanvas`.

This preserves visible freehand annotation style because WPF strokes include stylus points and drawing attributes such as color, width, and transparency.

## Save Behavior

The session service writes `session.json` atomically:

1. Serialize the full manifest to `session.json.tmp`.
2. Flush and close the temporary file.
3. Replace the existing `session.json` with the temp file using a same-directory move/replace operation.
4. Clean up the temp file if an exception occurs.

Assets are written before the manifest so `session.json` never points at assets that have not been created. For updates, unused old assets are removed after the new manifest is safely written.

If any part of save fails, the previous `session.json` remains valid. The app logs the failure and shows a concise error message.

## Load Behavior

Loading a session:

1. Reads `session.json`.
2. Validates `schemaVersion`.
3. Matches saved monitor records to current overlay windows.
4. Clears visible annotations on matched windows.
5. Restores pen and highlighter stroke collections.
6. Restores object annotations into the correct canvases in saved order.
7. Loads pasted images from sidecar PNG assets.
8. Clears undo/redo history for loaded windows.
9. Clears selection and any partial edit state.

Loading does not restore active tool, zoom mode, HUD state, selection, or undo/redo history.

## Service Boundaries

New model files should hold serializable DTOs, separate from WPF UI objects:

- `SessionManifest`
- `SessionMonitorData`
- `SessionLayerData`
- `SessionAnnotationData`
- `SessionRectData`
- `SessionPointData`

New service responsibilities:

- `SessionStorageService`
  - owns the sessions root path
  - creates session directories
  - reads/writes manifests
  - writes/loads sidecar image assets
  - lists recent sessions
  - renames, duplicates, and deletes sessions
  - performs atomic manifest writes

Overlay responsibilities:

- `OverlayWindow` exports a serializable monitor snapshot.
- `OverlayWindow` imports a serializable monitor snapshot.
- `OverlayWindow` converts between WPF UI elements/strokes and session DTOs.
- `OverlayWindow` clears selection, partial edits, and undo/redo history after import.

Manager responsibilities:

- `OverlayManager` coordinates session save/load across all overlay windows.
- `OverlayManager` tracks the current loaded session ID.
- `OverlayManager` exposes methods used by the tray service:
  - save current session
  - save current session as a named session
  - load session
  - rename current session
  - duplicate current session
  - delete current session
  - list recent sessions

Tray responsibilities:

- `TrayService` displays session commands.
- `TrayService` raises events to `App`.
- `App` wires tray events to `OverlayManager` and `SessionStorageService`.

## Error Handling

Expected user-facing failures:

- session file is missing
- session file has unsupported `schemaVersion`
- session JSON is invalid
- sidecar image asset is missing or invalid
- save fails due to file permissions or locked files

For load failures, ScreenInk should leave the current visible annotations unchanged. To keep this behavior reliable, the load path must fully read and validate the manifest and required assets before mutating overlay windows.

For partial monitor mismatches, ScreenInk should load matched monitors and skip unmatched saved monitors without failing the whole session.

All failures should be logged through `LoggingService`. User-facing messages should be concise and specific enough to explain the failed command.

## Testing Strategy

Add a focused test project for session models and storage. Tests should cover:

- creating a new session manifest with `schemaVersion = 1`
- saving writes one directory per session
- manifest writes are atomic from the caller perspective
- recent sessions are ordered by `updatedUtc` descending
- rename updates metadata without changing session ID or directory
- duplicate creates a new session ID and copies sidecar assets
- delete removes the session directory
- pasted image references are sidecar asset IDs
- monitor matching prefers device name and falls back to bounds/resolution
- unsupported schema versions fail without rewriting the file
- WPF ink stroke collections round-trip through the v1 base64 payload

Manual verification after implementation:

- Draw pen and highlighter strokes, shapes, text, and a pasted image.
- Save the session with a name.
- Clear annotations.
- Reopen the saved session from `Open Recent`.
- Confirm the visible result matches the saved work.
- Rename, duplicate, and delete the current session from the tray.
- Build the solution with `dotnet build ScreenInk.sln`.

## Stability Criteria

This slice is complete only when:

- users can save and reopen sessions from the tray
- open recent works across app restarts
- rename, duplicate, and delete operate on saved session directories
- pen and highlighter strokes restore as editable WPF ink strokes
- shapes, text, and pasted images restore visibly and remain editable/selectable
- pasted images are stored as sidecar PNG assets
- `session.json` includes `schemaVersion`
- saving uses atomic manifest replacement
- monitor matching does not rely only on device names
- transient UI state is not restored
- the solution builds successfully
