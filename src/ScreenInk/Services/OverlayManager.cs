using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ScreenInk.Helpers;
using ScreenInk.Models;

namespace ScreenInk.Services
{
    public class OverlayManager : IDisposable
    {
        private const double DefaultZoomFactor = 1.5;
        private const double MinZoomFactor = 1.0;
        private const double MaxZoomFactor = 4.0;
        private const double ZoomStep = 0.2;

        private readonly List<OverlayWindow> _overlayWindows = new();
        private readonly SettingsService _settingsService;
        private readonly SessionStorageService _sessionStorageService = new();
        private bool _isDrawModeActive;
        private bool _isFreezeModeActive;
        private bool _liveMagnifierInitialized;
        private bool _hudVisible;
        private ToolMode _lastActiveToolMode = ToolMode.Pen;
        private Dictionary<string, ImageSource?> _snapshotZoomRestoreBackgrounds = new();

        public bool IsDrawModeActive => _isDrawModeActive;
        public bool IsFreezeModeActive => _isFreezeModeActive;
        public ToolMode CurrentToolMode { get; private set; } = ToolMode.Pen;
        public ZoomMode CurrentZoomMode { get; private set; }
        public bool IsZoomActive => CurrentZoomMode != ZoomMode.None;
        public double ZoomFactor { get; private set; } = 1.0;
        public bool KeepMode { get; private set; }
        public bool IsHudVisible => _hudVisible;
        public string? CurrentSessionId { get; private set; }
        public string? CurrentSessionName { get; private set; }

        public OverlayManager(SettingsService settingsService)
        {
            _settingsService = settingsService;
            KeepMode = _settingsService.CurrentSettings.DefaultKeepMode;
            _hudVisible = _settingsService.CurrentSettings.ShowHud;
            CreateWindows();
            UpdateLayerPriorities();
            UpdateModeState();
            ApplyHudPreferences();
        }

        private void CreateWindows()
        {
            foreach (var screen in Screen.AllScreens)
            {
                var window = new OverlayWindow(this, _settingsService, screen);
                window.Show();
                _overlayWindows.Add(window);
            }
        }

        public void ToggleDrawMode()
        {
            if (_isDrawModeActive)
            {
                ExitDrawMode();
                return;
            }

            _isFreezeModeActive = false;
            ExitZoomMode();
            foreach (var window in _overlayWindows)
                window.SetFreezeBackground(null);

            _isDrawModeActive = true;
            foreach (var window in _overlayWindows)
                window.SetDrawMode(true);

            UpdateModeState();
        }

        public void ReactivateDrawMode()
        {
            if (!_isDrawModeActive)
            {
                _isFreezeModeActive = false;
                ExitZoomMode();
                foreach (var window in _overlayWindows)
                    window.SetFreezeBackground(null);

                _isDrawModeActive = true;
            }

            if (CurrentToolMode == ToolMode.Neutral)
                CurrentToolMode = _lastActiveToolMode;

            foreach (var window in _overlayWindows)
                window.SetDrawMode(true);

            UpdateModeState();
        }

        public void ToggleFreezeMode()
        {
            if (_isDrawModeActive && _isFreezeModeActive)
            {
                ExitDrawMode();
                return;
            }

            var captures = CaptureScreens();
            ExitZoomMode();
            _isFreezeModeActive = true;
            _isDrawModeActive = true;

            foreach (var window in _overlayWindows)
            {
                captures.TryGetValue(window.ScreenDeviceName, out var capture);
                window.SetFreezeBackground(capture);
                window.SetDrawMode(true);
            }

            UpdateModeState();
        }

        public void ExitDrawMode()
        {
            _isDrawModeActive = false;
            _isFreezeModeActive = false;
            ExitZoomMode();

            foreach (var window in _overlayWindows)
            {
                window.SetFreezeBackground(null);
                window.SetDrawMode(false);
            }

            if (!KeepMode)
            {
                foreach (var window in _overlayWindows)
                    window.ClearAnnotations();
            }

            UpdateModeState();
        }

        public void ToggleKeepMode()
        {
            KeepMode = !KeepMode;
            foreach (var window in _overlayWindows)
                window.UpdateHudKeepState(KeepMode);
        }

        public void ToggleHudVisibility()
        {
            _hudVisible = !_hudVisible;
            _settingsService.CurrentSettings.ShowHud = _hudVisible;
            _settingsService.Save();
            foreach (var window in _overlayWindows)
                window.UpdateHudVisibility(_hudVisible);
        }

        public void ApplyHudPreferences()
        {
            _hudVisible = _settingsService.CurrentSettings.ShowHud;
            foreach (var window in _overlayWindows)
            {
                window.ApplyHudPreferences();
                window.UpdateHudVisibility(_hudVisible);
            }
        }

        public void SetToolMode(ToolMode mode)
        {
            if (IsZoomActive)
                ExitZoomMode();

            if (IsActiveToolMode(mode))
                _lastActiveToolMode = mode;

            CurrentToolMode = mode;
            foreach (var window in _overlayWindows)
                window.UpdateToolMode(mode);
        }

        public void EnterNeutralMode()
        {
            SetToolMode(ToolMode.Neutral);
        }

        public void ToggleSnapshotZoom()
        {
            if (!_isDrawModeActive)
                return;

            if (CurrentZoomMode == ZoomMode.Snapshot)
            {
                ExitZoomMode();
                EnterNeutralMode();
                return;
            }

            if (CurrentZoomMode == ZoomMode.Live)
                ExitZoomMode();

            CurrentToolMode = ToolMode.Neutral;
            _snapshotZoomRestoreBackgrounds = _overlayWindows.ToDictionary(window => window.ScreenDeviceName, window => window.GetFreezeBackgroundSource());

            var captures = CaptureScreens();
            foreach (var window in _overlayWindows)
            {
                captures.TryGetValue(window.ScreenDeviceName, out var capture);
                window.SetFreezeBackground(capture);
            }

            CurrentZoomMode = ZoomMode.Snapshot;
            ZoomFactor = DefaultZoomFactor;
            var cursor = System.Windows.Forms.Cursor.Position;
            foreach (var window in _overlayWindows)
            {
                window.UpdateToolMode(CurrentToolMode);
                window.ApplySnapshotZoom(ZoomFactor, cursor);
            }

            UpdateModeState();
        }

        public void ToggleLiveZoom()
        {
            if (!_isDrawModeActive)
                return;

            if (CurrentZoomMode == ZoomMode.Live)
            {
                ExitZoomMode();
                EnterNeutralMode();
                return;
            }

            if (CurrentZoomMode == ZoomMode.Snapshot)
                ExitZoomMode();

            if (!_liveMagnifierInitialized && !Win32.MagInitialize())
                return;

            _liveMagnifierInitialized = true;
            CurrentToolMode = ToolMode.Neutral;
            CurrentZoomMode = ZoomMode.Live;
            ZoomFactor = DefaultZoomFactor;
            ApplyLiveZoom(System.Windows.Forms.Cursor.Position);

            foreach (var window in _overlayWindows)
                window.UpdateToolMode(CurrentToolMode);

            UpdateModeState();
        }

        public void ExitZoomMode()
        {
            if (CurrentZoomMode == ZoomMode.None)
                return;

            if (CurrentZoomMode == ZoomMode.Snapshot)
            {
                foreach (var window in _overlayWindows)
                {
                    _snapshotZoomRestoreBackgrounds.TryGetValue(window.ScreenDeviceName, out var background);
                    window.SetFreezeBackground(background);
                    window.ResetSnapshotZoom();
                }
                _snapshotZoomRestoreBackgrounds.Clear();
            }
            else if (CurrentZoomMode == ZoomMode.Live)
            {
                Win32.MagSetFullscreenTransform(1.0f, 0, 0);
                if (_liveMagnifierInitialized)
                {
                    Win32.MagUninitialize();
                    _liveMagnifierInitialized = false;
                }
            }

            CurrentZoomMode = ZoomMode.None;
            ZoomFactor = 1.0;
            UpdateModeState();
        }

        public void AdjustZoom(int wheelDelta, System.Drawing.Point globalCursor)
        {
            if (!IsZoomActive || wheelDelta == 0)
                return;

            double delta = wheelDelta > 0 ? ZoomStep : -ZoomStep;
            ZoomFactor = Math.Clamp(ZoomFactor + delta, MinZoomFactor, MaxZoomFactor);

            if (CurrentZoomMode == ZoomMode.Snapshot)
            {
                foreach (var window in _overlayWindows)
                    window.ApplySnapshotZoom(ZoomFactor, globalCursor);
            }
            else if (CurrentZoomMode == ZoomMode.Live)
            {
                ApplyLiveZoom(globalCursor);
            }

            UpdateModeState();
        }

        public int GetLayerPriority(ToolMode mode)
        {
            var s = _settingsService.CurrentSettings;
            return mode switch
            {
                ToolMode.Pen => s.PenLayerPriority,
                ToolMode.Highlighter => s.HighlighterLayerPriority,
                ToolMode.Text => s.TextLayerPriority,
                ToolMode.Arrow => s.ArrowLayerPriority,
                ToolMode.Rectangle => s.RectangleLayerPriority,
                ToolMode.Circle => s.CircleLayerPriority,
                ToolMode.Orbit => s.OrbitLayerPriority,
                ToolMode.Line => s.LineLayerPriority,
                _ => 0
            };
        }

        public void AdjustCurrentToolLayerPriority(int delta)
        {
            if (delta == 0)
                return;

            var s = _settingsService.CurrentSettings;
            switch (CurrentToolMode)
            {
                case ToolMode.Pen:
                    s.PenLayerPriority += delta;
                    break;
                case ToolMode.Highlighter:
                    s.HighlighterLayerPriority += delta;
                    break;
                case ToolMode.Text:
                    s.TextLayerPriority += delta;
                    break;
                case ToolMode.Arrow:
                    s.ArrowLayerPriority += delta;
                    break;
                case ToolMode.Rectangle:
                    s.RectangleLayerPriority += delta;
                    break;
                case ToolMode.Circle:
                    s.CircleLayerPriority += delta;
                    break;
                case ToolMode.Orbit:
                    s.OrbitLayerPriority += delta;
                    break;
                case ToolMode.Line:
                    s.LineLayerPriority += delta;
                    break;
                default:
                    return;
            }

            _settingsService.Save();
            UpdateLayerPriorities();
        }

        public void UpdateLayerPriorities()
        {
            foreach (var window in _overlayWindows)
            {
                window.UpdateLayerPriorities();
                window.UpdateToolMode(CurrentToolMode);
            }
        }

        public void ClearAllAnnotations()
        {
            foreach (var window in _overlayWindows)
                window.ClearAnnotations();
        }

        public IReadOnlyList<SessionSummary> ListRecentSessions()
        {
            return _sessionStorageService.ListRecentSessions();
        }

        public SessionManifest SaveSession(string name)
        {
            var assets = new Dictionary<string, byte[]>();
            var monitors = _overlayWindows.Select(window => window.ExportSessionMonitor(assets)).ToList();
            var manifest = _sessionStorageService.SaveSession(CurrentSessionId, name, monitors, assets);
            CurrentSessionId = manifest.Id;
            CurrentSessionName = manifest.Name;
            return manifest;
        }

        public void LoadSession(string sessionId)
        {
            var manifest = _sessionStorageService.LoadValidatedSession(sessionId);
            var current = _overlayWindows
                .Select(window => new { Window = window, Monitor = window.GetCurrentMonitorMetadata() })
                .ToList();
            var matches = SessionMonitorMatcher.Match(manifest.Monitors, current.Select(item => item.Monitor));

            foreach (var item in current)
            {
                if (!matches.TryGetValue(item.Monitor, out var savedMonitor))
                    continue;

                item.Window.ImportSessionMonitor(
                    savedMonitor,
                    assetRef => OverlayWindow.LoadPngImage(_sessionStorageService.ReadAssetBytes(manifest.Id, assetRef)));
            }

            CurrentSessionId = manifest.Id;
            CurrentSessionName = manifest.Name;
        }

        public SessionManifest RenameCurrentSession(string name)
        {
            if (string.IsNullOrWhiteSpace(CurrentSessionId))
                throw new InvalidOperationException("No current session is loaded.");

            var manifest = _sessionStorageService.RenameSession(CurrentSessionId, name);
            CurrentSessionName = manifest.Name;
            return manifest;
        }

        public SessionManifest DuplicateCurrentSession()
        {
            if (string.IsNullOrWhiteSpace(CurrentSessionId))
                throw new InvalidOperationException("No current session is loaded.");

            var manifest = _sessionStorageService.DuplicateSession(CurrentSessionId);
            CurrentSessionId = manifest.Id;
            CurrentSessionName = manifest.Name;
            return manifest;
        }

        public void DeleteCurrentSession()
        {
            if (string.IsNullOrWhiteSpace(CurrentSessionId))
                throw new InvalidOperationException("No current session is loaded.");

            _sessionStorageService.DeleteSession(CurrentSessionId);
            CurrentSessionId = null;
            CurrentSessionName = null;
        }

        public void TriggerUndo()
        {
            foreach (var window in _overlayWindows)
                window.Undo();
        }

        public void TriggerRedo()
        {
            foreach (var window in _overlayWindows)
                window.Redo();
        }

        public void CopyAnnotatedImageToClipboard()
        {
            var image = BuildAnnotatedImage();
            if (image != null)
                System.Windows.Clipboard.SetImage(image);
        }

        public void SaveAnnotatedImage()
        {
            var image = BuildAnnotatedImage();
            if (image == null)
                return;

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = ".png",
                Filter = "PNG Image|*.png",
                FileName = $"ScreenInk-{DateTime.Now:yyyyMMdd-HHmmss}.png"
            };

            if (dialog.ShowDialog() != true)
                return;

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var stream = File.Create(dialog.FileName);
            encoder.Save(stream);
        }

        private BitmapSource? BuildAnnotatedImage()
        {
            if (!_isDrawModeActive)
                return null;

            var virtualBounds = SystemInformation.VirtualScreen;
            if (virtualBounds.Width <= 0 || virtualBounds.Height <= 0)
                return null;

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                foreach (var window in _overlayWindows)
                {
                    var bitmap = window.RenderAnnotatedBitmap(!_isFreezeModeActive);
                    if (bitmap == null)
                        continue;

                    var bounds = window.ScreenBounds;
                    dc.DrawImage(bitmap, new Rect(bounds.X - virtualBounds.X, bounds.Y - virtualBounds.Y, bounds.Width, bounds.Height));
                }
            }

            var rtb = new RenderTargetBitmap(virtualBounds.Width, virtualBounds.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }

        private Dictionary<string, BitmapSource?> CaptureScreens()
        {
            var captures = new Dictionary<string, BitmapSource?>();
            foreach (var screen in Screen.AllScreens)
                captures[screen.DeviceName] = CaptureScreen(screen);

            return captures;
        }

        private static BitmapSource? CaptureScreen(Screen screen)
        {
            try
            {
                using var bitmap = new Bitmap(screen.Bounds.Width, screen.Bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var graphics = Graphics.FromImage(bitmap))
                    graphics.CopyFromScreen(screen.Bounds.Location, System.Drawing.Point.Empty, screen.Bounds.Size);

                using var memory = new MemoryStream();
                bitmap.Save(memory, ImageFormat.Png);
                memory.Position = 0;

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = memory;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        private void UpdateModeState()
        {
            foreach (var window in _overlayWindows)
                window.UpdateModeState(_isFreezeModeActive, CurrentZoomMode, ZoomFactor);
        }

        private static bool IsActiveToolMode(ToolMode mode)
        {
            return mode != ToolMode.Neutral && mode != ToolMode.PastedImage;
        }

        private void ApplyLiveZoom(System.Drawing.Point globalCursor)
        {
            var virtualScreen = SystemInformation.VirtualScreen;
            double viewportWidth = virtualScreen.Width / ZoomFactor;
            double viewportHeight = virtualScreen.Height / ZoomFactor;
            double xOffset = globalCursor.X - virtualScreen.Left - (viewportWidth / 2.0);
            double yOffset = globalCursor.Y - virtualScreen.Top - (viewportHeight / 2.0);
            xOffset = Math.Clamp(xOffset, 0, Math.Max(0, virtualScreen.Width - viewportWidth));
            yOffset = Math.Clamp(yOffset, 0, Math.Max(0, virtualScreen.Height - viewportHeight));
            Win32.MagSetFullscreenTransform((float)ZoomFactor, (int)Math.Round(xOffset), (int)Math.Round(yOffset));
        }

        public void Dispose()
        {
            foreach (var window in _overlayWindows)
                window.Close();
            _overlayWindows.Clear();
        }
    }
}

