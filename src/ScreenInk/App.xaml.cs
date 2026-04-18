using System;
using System.Threading;
using System.Windows;
using ScreenInk.Services;
using MessageBox = System.Windows.MessageBox;

namespace ScreenInk
{
    public partial class App : System.Windows.Application
    {
        private Mutex _singleInstanceMutex;
        private TrayService _trayService;
        private GlobalHotkeyService _hotkeyService;
        private OverlayManager _overlayManager;
        private SettingsService _settingsService;
        private StartupService _startupService;
        
        private int _mainHotkeyId = -1;
        private int _settingsHotkeyId = -1;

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
                {
                    _startupService.EnableStartup();
                }

                _overlayManager = new OverlayManager(_settingsService);

                // Apply persisted theme before any window opens
                ApplyTheme(_settingsService.CurrentSettings.Theme);

                _trayService = new TrayService(_settingsService, _startupService);
                _trayService.OnExitClicked += () => Current.Shutdown();
                _trayService.OnClearClicked += () => _overlayManager.ClearAllAnnotations();
                _trayService.OnToggleDrawModeClicked += () => _overlayManager.ToggleDrawMode();
                _trayService.OnSettingsClicked += OpenSettings;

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

                var settings = _settingsService.CurrentSettings;
                
                _mainHotkeyId = _hotkeyService.RegisterKey(settings.MainHotkeyModifiers, settings.MainHotkeyKey, () => _overlayManager.ToggleDrawMode());
                if (_mainHotkeyId == -1) LoggingService.Log("Failed to register main hotkey.");

                _settingsHotkeyId = _hotkeyService.RegisterKey(settings.SettingsHotkeyModifiers, settings.SettingsHotkeyKey, () => OpenSettings());
                if (_settingsHotkeyId == -1) LoggingService.Log("Failed to register settings hotkey.");
            }
            catch (Exception ex)
            {
                LoggingService.LogError(ex);
            }
        }

        private void OpenSettings()
        {
            // First run on UI thread to ensure it's top
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                var settingsWindow = new SettingsWindow(_settingsService, this);
                settingsWindow.Show();
                settingsWindow.Activate();
            });
        }

        private void Application_Exit(object sender, ExitEventArgs e)
        {
            _overlayManager?.Dispose();
            _hotkeyService?.Dispose();
            _trayService?.Dispose();
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }

        /// <summary>
        /// Swaps the first merged ResourceDictionary entry (the theme) at runtime.
        /// theme: "Light" | "Dark" | "System" (falls back to Windows dark-mode detection).
        /// </summary>
        public static void ApplyTheme(string theme)
        {
            string source;
            if (theme == "System")
            {
                // Detect Windows dark-mode via registry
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
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                return val is int i && i == 0;
            }
            catch { return false; }
        }
    }
}
