using System;
using System.Collections.Generic;
using System.Windows.Forms;
using ScreenInk.Models;

namespace ScreenInk.Services
{
    public class OverlayManager : IDisposable
    {
        private readonly List<OverlayWindow> _overlayWindows = new List<OverlayWindow>();
        private readonly SettingsService _settingsService;
        private bool _isDrawModeActive = false;

        public bool IsDrawModeActive => _isDrawModeActive;
        public ToolMode CurrentToolMode { get; private set; } = ToolMode.Pen;

        /// <summary>
        /// When true, Esc exits draw mode but leaves annotations on screen.
        /// When false, Esc exits draw mode AND clears all annotations.
        /// </summary>
        public bool KeepMode { get; private set; }

        public OverlayManager(SettingsService settingsService)
        {
            _settingsService = settingsService;
            KeepMode = _settingsService.CurrentSettings.DefaultKeepMode;
            CreateWindows();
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
            _isDrawModeActive = !_isDrawModeActive;
            foreach (var window in _overlayWindows)
                window.SetDrawMode(_isDrawModeActive);
        }

        public void ExitDrawMode()
        {
            _isDrawModeActive = false;
            foreach (var window in _overlayWindows)
                window.SetDrawMode(false);

            // If Keep is OFF, clear annotations on exit.
            if (!KeepMode)
            {
                foreach (var window in _overlayWindows)
                    window.ClearAnnotations();
            }
        }

        public void ToggleKeepMode()
        {
            KeepMode = !KeepMode;
            // Notify all windows to update HUD.
            foreach (var window in _overlayWindows)
                window.UpdateHudKeepState(KeepMode);
        }

        public void SetToolMode(ToolMode mode)
        {
            CurrentToolMode = mode;
            foreach (var window in _overlayWindows)
                window.UpdateToolMode(mode);
        }

        public void ClearAllAnnotations()
        {
            foreach (var window in _overlayWindows)
                window.ClearAnnotations();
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

        public void Dispose()
        {
            foreach (var window in _overlayWindows)
                window.Close();
            _overlayWindows.Clear();
        }
    }
}
