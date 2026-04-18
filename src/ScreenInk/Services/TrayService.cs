using System;
using System.Drawing;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace ScreenInk.Services
{
    public class TrayService : IDisposable
    {
        private NotifyIcon _notifyIcon;

        public event Action OnSettingsClicked;
        public event Action OnClearClicked;
        public event Action OnExitClicked;
        public event Action OnToggleDrawModeClicked;

        private SettingsService _settingsService;
        private StartupService _startupService;

        public TrayService(SettingsService settingsService, StartupService startupService)
        {
            _settingsService = settingsService;
            _startupService = startupService;

            _notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application, // Use default icon temporarily or extract from exe
                Visible = true,
                Text = "ScreenInk"
            };

            UpdateContextMenu();
        }

        public void UpdateContextMenu()
        {
            var contextMenu = new ContextMenuStrip();

            var toggleDrawModeMenuItem = new ToolStripMenuItem("Enable/Disable Draw Mode");
            toggleDrawModeMenuItem.Click += (s, e) => OnToggleDrawModeClicked?.Invoke();

            var settingsMenuItem = new ToolStripMenuItem("Settings...");
            settingsMenuItem.Click += (s, e) => OnSettingsClicked?.Invoke();

            var clearMenuItem = new ToolStripMenuItem("Clear Annotations");
            clearMenuItem.Click += (s, e) => OnClearClicked?.Invoke();

            var startupMenuItem = new ToolStripMenuItem("Launch at Startup");
            startupMenuItem.Checked = _settingsService.CurrentSettings.LaunchAtStartup;
            startupMenuItem.Click += (s, e) =>
            {
                bool newState = !startupMenuItem.Checked;
                startupMenuItem.Checked = newState;
                _settingsService.CurrentSettings.LaunchAtStartup = newState;
                _settingsService.Save();

                if (newState)
                    _startupService.EnableStartup();
                else
                    _startupService.DisableStartup();
            };

            var exitMenuItem = new ToolStripMenuItem("Exit");
            exitMenuItem.Click += (s, e) => OnExitClicked?.Invoke();

            contextMenu.Items.Add(toggleDrawModeMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(settingsMenuItem);
            contextMenu.Items.Add(clearMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(startupMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(exitMenuItem);

            _notifyIcon.ContextMenuStrip = contextMenu;
        }

        public void Dispose()
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
        }
    }
}
