using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SleepTimerApp.Services
{
    public static class SystemActions
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool LockWorkStation();

        public static bool ScheduleShutdownSeconds(int seconds, out string errorMessage)
        {
            errorMessage = null;
            if (seconds < 1 || seconds > 86400)
            {
                errorMessage = "关机时长超出范围（需在 1 分钟至 24 小时之间）";
                return false;
            }

            // Clear any pre-existing Windows shutdown schedule first to avoid error 1190
            RunShutdownCommand("-a");

            int code = RunShutdownCommand(string.Format(CultureInfo.InvariantCulture, "-s -t {0}", seconds));
            if (code != 0)
            {
                errorMessage = string.Format(CultureInfo.InvariantCulture, "系统定时关机命令返回错误码 {0}", code);
                return false;
            }
            return true;
        }

        public static bool CancelShutdown()
        {
            int code = RunShutdownCommand("-a");
            // 0 = aborted, 1116 = no shutdown was in progress (both are safe end states)
            return code == 0 || code == 1116;
        }

        public static bool LockScreenNow()
        {
            try
            {
                if (LockWorkStation())
                {
                    return true;
                }
            }
            catch
            {
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("rundll32.exe", "user32.dll,LockWorkStation");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static int RunShutdownCommand(string arguments)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("shutdown.exe", arguments);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return -1;
                    if (!p.WaitForExit(5000))
                    {
                        try { p.Kill(); } catch { }
                        return -2;
                    }
                    return p.ExitCode;
                }
            }
            catch
            {
                return -3;
            }
        }
    }
}
