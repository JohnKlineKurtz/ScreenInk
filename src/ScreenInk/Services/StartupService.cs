using System.IO;
using Microsoft.Win32;
using System.Reflection;

namespace ScreenInk.Services
{
    public class StartupService
    {
        private const string AppName = "ScreenInk";
        private const string RegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        public void EnableStartup()
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(RegistryKey, true);
                if (key != null)
                {
                    string? appPath = System.Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(appPath))
                    {
                        key.SetValue(AppName, $"\"{appPath}\"");
                    }
                }
            }
            catch { }
        }

        public void DisableStartup()
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(RegistryKey, true);
                key?.DeleteValue(AppName, false);
            }
            catch { }
        }
    }
}
