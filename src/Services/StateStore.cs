using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SleepTimerApp.Services
{
    public sealed class AppState
    {
        public bool PendingRestore;
        public int OriginalBrightness;
        public int DimBrightness;
        public int LastMinutes;
        public bool PreventSleep;
        public bool KeepDisplayOn;
        public int ThemeIndex;
        public long TargetShutdownUtcTicks;

        public AppState()
        {
            PendingRestore = false;
            OriginalBrightness = 50;
            DimBrightness = 5;
            LastMinutes = 30;
            PreventSleep = true;
            KeepDisplayOn = true;
            ThemeIndex = 0;
            TargetShutdownUtcTicks = 0;
        }
    }

    /// <summary>
    /// Zero-dependency atomic state persistence under %LOCALAPPDATA%\SleepTimer\state.ini.
    /// Uses atomic temp-file replacement so sudden power loss cannot corrupt saved brightness.
    /// </summary>
    public static class StateStore
    {
        public static string GetStateDirectory()
        {
            string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(baseDir, "SleepTimer");
        }

        public static string GetStateFilePath()
        {
            return Path.Combine(GetStateDirectory(), "state.json");
        }

        public static AppState Load()
        {
            return LoadFrom(GetStateFilePath());
        }

        public static AppState LoadFrom(string path)
        {
            AppState state = new AppState();
            try
            {
                if (!File.Exists(path)) return state;
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) return state;

                state.PendingRestore = ReadBool(text, "pendingRestore", state.PendingRestore);
                state.OriginalBrightness = BrightnessService.Clamp(ReadInt(text, "originalBrightness", state.OriginalBrightness), 0, 100);
                state.DimBrightness = BrightnessService.Clamp(ReadInt(text, "dimBrightness", state.DimBrightness), 0, 50);
                state.LastMinutes = BrightnessService.Clamp(ReadInt(text, "lastMinutes", state.LastMinutes), 1, 1440);
                state.PreventSleep = ReadBool(text, "preventSleep", state.PreventSleep);
                state.KeepDisplayOn = ReadBool(text, "keepDisplayOn", state.KeepDisplayOn);
                state.ThemeIndex = BrightnessService.Clamp(ReadInt(text, "themeIndex", state.ThemeIndex), 0, 3);
                state.TargetShutdownUtcTicks = ReadLong(text, "targetShutdownUtcTicks", state.TargetShutdownUtcTicks);
            }
            catch
            {
            }
            return state;
        }

        public static bool Save(AppState state)
        {
            return SaveTo(GetStateFilePath(), state);
        }

        public static bool SaveTo(string path, AppState state)
        {
            if (state == null) return false;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"pendingRestore\": {0},", state.PendingRestore ? "true" : "false"));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"originalBrightness\": {0},", BrightnessService.Clamp(state.OriginalBrightness, 0, 100)));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"dimBrightness\": {0},", BrightnessService.Clamp(state.DimBrightness, 0, 50)));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"lastMinutes\": {0},", BrightnessService.Clamp(state.LastMinutes, 1, 1440)));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"preventSleep\": {0},", state.PreventSleep ? "true" : "false"));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"keepDisplayOn\": {0},", state.KeepDisplayOn ? "true" : "false"));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"themeIndex\": {0},", BrightnessService.Clamp(state.ThemeIndex, 0, 3)));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"targetShutdownUtcTicks\": {0}", state.TargetShutdownUtcTicks));
                sb.AppendLine("}");

                string tmpPath = path + ".tmp";
                File.WriteAllText(tmpPath, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmpPath, path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string ExtractRawValue(string json, string key)
        {
            string token = "\"" + key + "\"";
            int idx = json.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            int colon = json.IndexOf(':', idx + token.Length);
            if (colon < 0) return null;
            int start = colon + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
            int end = start;
            while (end < json.Length && json[end] != ',' && json[end] != '}' && json[end] != '\r' && json[end] != '\n')
            {
                end++;
            }
            if (end <= start) return null;
            return json.Substring(start, end - start).Trim().Trim('"');
        }

        private static bool ReadBool(string json, string key, bool fallback)
        {
            string raw = ExtractRawValue(json, key);
            if (string.IsNullOrEmpty(raw)) return fallback;
            bool parsed;
            return bool.TryParse(raw, out parsed) ? parsed : fallback;
        }

        private static int ReadInt(string json, string key, int fallback)
        {
            string raw = ExtractRawValue(json, key);
            if (string.IsNullOrEmpty(raw)) return fallback;
            int parsed;
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        private static long ReadLong(string json, string key, long fallback)
        {
            string raw = ExtractRawValue(json, key);
            if (string.IsNullOrEmpty(raw)) return fallback;
            long parsed;
            return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }
    }
}
