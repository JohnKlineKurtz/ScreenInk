using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ScreenInk.Models;
using Application = System.Windows.Application;

namespace ScreenInk.Services
{
    public class TrayService : IDisposable
    {
        private NotifyIcon _notifyIcon;

        public event Action? OnSettingsClicked;
        public event Action? OnClearClicked;
        public event Action? OnExitClicked;
        public event Action? OnToggleDrawModeClicked;
        public event Action? OnSaveSessionClicked;
        public event Action<string>? OnOpenSessionClicked;
        public event Action? OnRenameSessionClicked;
        public event Action? OnDuplicateSessionClicked;
        public event Action? OnDeleteSessionClicked;

        public Func<IReadOnlyList<SessionSummary>>? RecentSessionsProvider { get; set; }

        private SettingsService _settingsService;
        private StartupService _startupService;

        public TrayService(SettingsService settingsService, StartupService startupService)
        {
            _settingsService = settingsService;
            _startupService = startupService;

            _notifyIcon = new NotifyIcon
            {
                Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!), //SystemIcons.Application, // Use default icon temporarily or extract from exe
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

            var sessionsMenuItem = new ToolStripMenuItem("Sessions");
            var saveSessionMenuItem = new ToolStripMenuItem("Save Session...");
            saveSessionMenuItem.Click += (s, e) => OnSaveSessionClicked?.Invoke();

            var openRecentMenuItem = new ToolStripMenuItem("Open Recent");
            var recent = RecentSessionsProvider?.Invoke() ?? Array.Empty<SessionSummary>();
            if (recent.Count == 0)
            {
                var emptyRecentMenuItem = new ToolStripMenuItem("(No recent sessions)") { Enabled = false };
                openRecentMenuItem.DropDownItems.Add(emptyRecentMenuItem);
            }
            else
            {
                foreach (var session in recent)
                {
                    var sessionMenuItem = new ToolStripMenuItem(session.Name);
                    sessionMenuItem.Click += (s, e) => OnOpenSessionClicked?.Invoke(session.Id);
                    openRecentMenuItem.DropDownItems.Add(sessionMenuItem);
                }
            }

            var renameSessionMenuItem = new ToolStripMenuItem("Rename Current Session...");
            renameSessionMenuItem.Click += (s, e) => OnRenameSessionClicked?.Invoke();

            var duplicateSessionMenuItem = new ToolStripMenuItem("Duplicate Current Session...");
            duplicateSessionMenuItem.Click += (s, e) => OnDuplicateSessionClicked?.Invoke();

            var deleteSessionMenuItem = new ToolStripMenuItem("Delete Current Session...");
            deleteSessionMenuItem.Click += (s, e) => OnDeleteSessionClicked?.Invoke();

            sessionsMenuItem.DropDownItems.Add(saveSessionMenuItem);
            sessionsMenuItem.DropDownItems.Add(openRecentMenuItem);
            sessionsMenuItem.DropDownItems.Add(new ToolStripSeparator());
            sessionsMenuItem.DropDownItems.Add(renameSessionMenuItem);
            sessionsMenuItem.DropDownItems.Add(duplicateSessionMenuItem);
            sessionsMenuItem.DropDownItems.Add(deleteSessionMenuItem);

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
            contextMenu.Items.Add(sessionsMenuItem);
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
