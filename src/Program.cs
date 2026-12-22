using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using SleepTimerApp.Services;
using SleepTimerApp.UI;

namespace SleepTimerApp
{
    public static class Program
    {
        private const string SingleInstanceMutexName = "Local\\SleepTimerApp_SingleInstance_v2";

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args != null && args.Length > 0)
                {
                    if (HasArg(args, StartupManager.RestoreArg))
                    {
                        return RunSilentBrightnessRestore();
                    }

                    if (HasArg(args, "--preview"))
                    {
                        return RunPreviewMode(args);
                    }
                }

                bool createdNew;
                using (Mutex mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
                {
                    if (!createdNew)
                    {
                        MessageBox.Show("SleepTimer 已经在运行中。", "SleepTimer", MessageBoxButton.OK, MessageBoxImage.Information);
                        return 0;
                    }

                    Application app = new Application();
                    MainWindow window = new MainWindow();
                    app.SessionEnding += delegate
                    {
                        window.NotifySystemShutdown();
                    };
                    return app.Run(window);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("SleepTimer 启动异常：\n" + ex.Message, "SleepTimer", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private static int RunSilentBrightnessRestore()
        {
            AppState state = StateStore.Load();
            if (state.PendingRestore)
            {
                BrightnessService.RestoreBrightnessWithRetry(state.OriginalBrightness);
                state.PendingRestore = false;
                state.TargetShutdownUtcTicks = 0;
                StateStore.Save(state);
            }
            StartupManager.DisableRestoreOnStartup();
            return 0;
        }

        private static int RunPreviewMode(string[] args)
        {
            string outPath = GetArgValue(args, "--preview");
            if (string.IsNullOrWhiteSpace(outPath)) return 2;

            int themeIdx = 0;
            string themeStr = GetArgValue(args, "--theme");
            if (!string.IsNullOrWhiteSpace(themeStr))
            {
                int.TryParse(themeStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out themeIdx);
            }
            bool running = HasArg(args, "--running");

            Application app = new Application();
            MainWindow window = new MainWindow();
            window.RenderPreviewSnapshot(outPath, themeIdx, running);
            window.Close();
            return 0;
        }

        private static bool HasArg(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetArgValue(string[] args, string flag)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
