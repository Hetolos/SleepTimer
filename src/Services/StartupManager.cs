using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace SleepTimerApp.Services
{
    public static class StartupManager
    {
        public const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "SleepTimerBrightnessRestore";
        public const string RestoreArg = "--restore-brightness";

        public static string GetCurrentExecutablePath()
        {
            try
            {
                Process current = Process.GetCurrentProcess();
                if (current != null && current.MainModule != null && !string.IsNullOrEmpty(current.MainModule.FileName))
                {
                    return current.MainModule.FileName;
                }
            }
            catch
            {
            }
            return Assembly.GetExecutingAssembly().Location;
        }

        public static bool EnableRestoreOnStartup()
        {
            return EnableRestoreOnStartup(GetCurrentExecutablePath());
        }

        public static bool EnableRestoreOnStartup(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return false;
            try
            {
                string fullPath = Path.GetFullPath(exePath);
                string command = string.Format("\"{0}\" {1}", fullPath, RestoreArg);
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunRegistryPath))
                {
                    if (key == null) return false;
                    key.SetValue(ValueName, command, RegistryValueKind.String);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool DisableRestoreOnStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null) return true;
                    if (key.GetValue(ValueName) != null)
                    {
                        key.DeleteValue(ValueName, false);
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsRestoreOnStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(ValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
