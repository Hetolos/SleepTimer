using System;
using System.Management;
using System.Threading;

namespace SleepTimerApp.Services
{
    public static class BrightnessService
    {
        public static int? TryGetBrightness()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            object val = obj["CurrentBrightness"];
                            if (val != null)
                            {
                                return Clamp(Convert.ToInt32(val), 0, 100);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static int GetBrightnessOrDefault(int fallback)
        {
            int? val = TryGetBrightness();
            return val.HasValue ? val.Value : Clamp(fallback, 0, 100);
        }

        public static bool SetBrightness(int level)
        {
            int clamped = Clamp(level, 0, 100);
            bool anySuccess = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mObj in results)
                    {
                        using (mObj)
                        {
                            mObj.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)clamped });
                            anySuccess = true;
                        }
                    }
                }
            }
            catch
            {
                return false;
            }
            return anySuccess;
        }

        public static bool RestoreBrightnessWithRetry(int targetLevel)
        {
            int clamped = Clamp(targetLevel, 0, 100);
            int[] delaysMs = new int[] { 0, 1500, 3500 };

            for (int i = 0; i < delaysMs.Length; i++)
            {
                if (delaysMs[i] > 0)
                {
                    Thread.Sleep(delaysMs[i]);
                }

                if (SetBrightness(clamped))
                {
                    Thread.Sleep(250);
                    int? verify = TryGetBrightness();
                    if (!verify.HasValue || Math.Abs(verify.Value - clamped) <= 2)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
