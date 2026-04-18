using System.Diagnostics;
using System.IO;
using System;

namespace ScreenInk.Services
{
    public static class LoggingService
    {
        private static string _logPath;

        static LoggingService()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string logFolder = Path.Combine(localAppData, "ScreenInk", "logs");
            if (!Directory.Exists(logFolder))
            {
                Directory.CreateDirectory(logFolder);
            }
            _logPath = Path.Combine(logFolder, "app.log");
        }

        public static void Log(string message)
        {
            try
            {
                File.AppendAllText(_logPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {message}\n");
            }
            catch { }
        }

        public static void LogError(Exception ex)
        {
            Log($"ERROR: {ex.Message}\n{ex.StackTrace}");
        }
    }
}
