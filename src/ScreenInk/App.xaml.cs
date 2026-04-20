using System;
using System.Threading;
using System.Windows;
using ScreenInk.Services;
using MessageBox = System.Windows.MessageBox;

namespace ScreenInk
{
    public partial class App : System.Windows.Application
    {
        private Mutex _singleInstanceMutex = null!;
        private TrayService _trayService = null!;
        private GlobalHotkeyService _hotkeyService = null!;
        private OverlayManager _overlayManager = null!;
        private SettingsService _settingsService = null!;
        private StartupService _startupService = null!;
        private SettingsWindow? _settingsWindow;

        private int _mainHotkeyId = -1;
        private int _settingsHotkeyId = -1;
        private int _freezeHotkeyId = -1;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "ScreenInkSingleInstanceMutex_WPF", out createdNew);

            if (!createdNew)
            {
                MessageBox.Show("ScreenInk is already running in the system tray.", "ScreenInk", MessageBoxButton.OK, MessageBoxImage.Information);
                Current.Shutdown();
                return;
            }

            try
            {
                _settingsService = new SettingsService();
                _startupService = new StartupService();

                if (_settingsService.CurrentSettings.LaunchAtStartup)
                    _startupService.EnableStartup();

                _overlayManager = new OverlayManager(_settingsService);
                ApplyTheme(_settingsService.CurrentSettings.Theme);

                _trayService = new TrayService(_settingsService, _startupService);
                _trayService.OnExitClicked += () => Current.Shutdown();
                _trayService.OnClearClicked += () => _overlayManager.ClearAllAnnotations();
                _trayService.OnToggleDrawModeClicked += () => _overlayManager.ToggleDrawMode();
                _trayService.OnSettingsClicked += OpenSettings;
                _trayService.RecentSessionsProvider = () => _overlayManager.ListRecentSessions();
                _trayService.OnSaveSessionClicked += SaveSessionFromTray;
                _trayService.OnOpenSessionClicked += OpenSessionFromTray;
                _trayService.OnRenameSessionClicked += RenameSessionFromTray;
                _trayService.OnDuplicateSessionClicked += DuplicateSessionFromTray;
                _trayService.OnDeleteSessionClicked += DeleteSessionFromTray;

                _hotkeyService = new GlobalHotkeyService();
                RegisterMainHotkey();

                LoggingService.Log("App started successfully.");
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
                MessageBox.Show("An error occurred starting ScreenInk. Check logs for details.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Current.Shutdown();
            }
        }

        public void RegisterMainHotkey()
        {
            try
            {
                if (_mainHotkeyId != -1) _hotkeyService.UnregisterKey(_mainHotkeyId);
                if (_settingsHotkeyId != -1) _hotkeyService.UnregisterKey(_settingsHotkeyId);
                if (_freezeHotkeyId != -1) _hotkeyService.UnregisterKey(_freezeHotkeyId);

                var settings = _settingsService.CurrentSettings;

                _mainHotkeyId = _hotkeyService.RegisterKey(settings.MainHotkeyModifiers, settings.MainHotkeyKey, () => _overlayManager.ReactivateDrawMode());
                if (_mainHotkeyId == -1) LoggingService.Log("Failed to register main hotkey.");

                _settingsHotkeyId = _hotkeyService.RegisterKey(settings.SettingsHotkeyModifiers, settings.SettingsHotkeyKey, OpenSettings);
                if (_settingsHotkeyId == -1) LoggingService.Log("Failed to register settings hotkey.");

                _freezeHotkeyId = _hotkeyService.RegisterKey(settings.FreezeHotkeyModifiers, settings.FreezeHotkeyKey, () => _overlayManager.ToggleFreezeMode());
                if (_freezeHotkeyId == -1) LoggingService.Log("Failed to register freeze hotkey.");
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
            }
        }

        public void ApplyOverlayUiSettings()
        {
            try
            {
                _overlayManager?.ApplyHudPreferences();
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
            }
        }

        private void OpenSettings()
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                if (_settingsWindow != null)
                {
                    if (_settingsWindow.WindowState == WindowState.Minimized)
                        _settingsWindow.WindowState = WindowState.Normal;

                    _settingsWindow.Activate();
                    _settingsWindow.Focus();
                    return;
                }

                _settingsWindow = new SettingsWindow(_settingsService, this);
                _settingsWindow.Closed += (_, _) => _settingsWindow = null;
                _settingsWindow.Show();
                _settingsWindow.Activate();
            });
        }

        private void SaveSessionFromTray()
        {
            try
            {
                var defaultName = _overlayManager.CurrentSessionName;
                if (string.IsNullOrWhiteSpace(defaultName))
                    defaultName = $"Session {DateTime.Now:yyyy-MM-dd HHmm}";

                var name = PromptForText("Save Session", "Session name:", defaultName);
                if (string.IsNullOrWhiteSpace(name))
                    return;

                _overlayManager.SaveSession(name);
                _trayService.UpdateContextMenu();
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
                MessageBox.Show(ex.Message, "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenSessionFromTray(string sessionId)
        {
            try
            {
                _overlayManager.LoadSession(sessionId);
                _trayService.UpdateContextMenu();
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
                MessageBox.Show(ex.Message, "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RenameSessionFromTray()
        {
            try
            {
                var currentName = _overlayManager.CurrentSessionName;
                if (string.IsNullOrWhiteSpace(_overlayManager.CurrentSessionId) || string.IsNullOrWhiteSpace(currentName))
                {
                    MessageBox.Show("No current session is loaded.", "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var name = PromptForText("Rename Session", "Session name:", currentName);
                if (string.IsNullOrWhiteSpace(name))
                    return;

                _overlayManager.RenameCurrentSession(name);
                _trayService.UpdateContextMenu();
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
                MessageBox.Show(ex.Message, "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DuplicateSessionFromTray()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_overlayManager.CurrentSessionId))
                {
                    MessageBox.Show("No current session is loaded.", "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                _overlayManager.DuplicateCurrentSession();
                _trayService.UpdateContextMenu();
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
                MessageBox.Show(ex.Message, "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DeleteSessionFromTray()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_overlayManager.CurrentSessionId))
                {
                    MessageBox.Show("No current session is loaded.", "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    "Delete the current saved session? Visible annotations will stay on screen.",
                    "ScreenInk Session",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                    return;

                _overlayManager.DeleteCurrentSession();
                _trayService.UpdateContextMenu();
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
                MessageBox.Show(ex.Message, "ScreenInk Session", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string PromptForText(string title, string prompt, string defaultValue)
        {
            return Microsoft.VisualBasic.Interaction.InputBox(prompt, title, defaultValue).Trim();
        }

        private void Application_Exit(object sender, ExitEventArgs e)
        {
            _overlayManager?.Dispose();
            _hotkeyService?.Dispose();
            _trayService?.Dispose();
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }

        public static void ApplyTheme(string theme)
        {
            string source;
            if (theme == "System")
            {
                bool isDarkMode = IsWindowsDarkMode();
                source = isDarkMode ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml";
            }
            else
            {
                source = theme == "Light" ? "Themes/LightTheme.xaml" : "Themes/DarkTheme.xaml";
            }

            var newDict = new ResourceDictionary
            {
                Source = new Uri(source, UriKind.Relative)
            };

            var merged = System.Windows.Application.Current.Resources.MergedDictionaries;
            if (merged.Count > 0)
                merged[0] = newDict;
            else
                merged.Add(newDict);
        }

        private static bool IsWindowsDarkMode()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                return val is int i && i == 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
