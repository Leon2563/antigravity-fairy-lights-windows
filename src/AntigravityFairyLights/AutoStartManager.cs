using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace AntigravityFairyLights
{
    public static class AutoStartManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "AntigravityFairyLights";

        public static string GetCurrentExecutablePath()
        {
            return Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        }

        public static bool IsEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                var val = key?.GetValue(ValueName) as string;
                return !string.IsNullOrWhiteSpace(val);
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enabled, string? exePath = null)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                    ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
                if (key == null) return false;

                if (enabled)
                {
                    var path = string.IsNullOrWhiteSpace(exePath) ? GetCurrentExecutablePath() : exePath;
                    if (string.IsNullOrWhiteSpace(path)) return false;
                    key.SetValue(ValueName, $"\"{path}\"");
                }
                else
                {
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void Remove()
        {
            SetEnabled(false);
        }
    }
}
