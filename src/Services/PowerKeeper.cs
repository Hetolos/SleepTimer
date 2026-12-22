using System;
using System.Runtime.InteropServices;

namespace SleepTimerApp.Services
{
    /// <summary>
    /// Process-scoped dual-layer anti-sleep engine:
    /// 1) Windows Modern Power Requests (PowerCreateRequest / PowerSetRequest)
    ///    supporting Modern Standby (S0 Low Power Idle) via ExecutionRequired + SystemRequired + optional DisplayRequired.
    /// 2) Legacy SetThreadExecutionState fallback for full compatibility across S0 and S3 machines.
    /// Never mutates global Windows power plans; OS automatically reclaims handles if the process exits.
    /// </summary>
    public sealed class PowerKeeper : IDisposable
    {
        private const uint POWER_REQUEST_CONTEXT_VERSION = 0;
        private const uint POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x00000001;

        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;

        private enum POWER_REQUEST_TYPE
        {
            PowerRequestDisplayRequired = 0,
            PowerRequestSystemRequired = 1,
            PowerRequestAwayModeRequired = 2,
            PowerRequestExecutionRequired = 3
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct REASON_CONTEXT
        {
            public uint Version;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string SimpleReasonString;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT context);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool PowerSetRequest(IntPtr powerRequest, POWER_REQUEST_TYPE requestType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool PowerClearRequest(IntPtr powerRequest, POWER_REQUEST_TYPE requestType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);

        private readonly object _sync = new object();
        private IntPtr _handle = IntPtr.Zero;
        private bool _hasExecution;
        private bool _hasSystem;
        private bool _hasDisplay;
        private bool _isActive;
        private bool _keepDisplayOn;

        public bool IsActive
        {
            get { lock (_sync) { return _isActive; } }
        }

        public bool KeepDisplayOn
        {
            get { lock (_sync) { return _keepDisplayOn; } }
        }

        public bool Acquire(bool keepDisplayOn)
        {
            lock (_sync)
            {
                ReleaseInternal();

                REASON_CONTEXT ctx = new REASON_CONTEXT();
                ctx.Version = POWER_REQUEST_CONTEXT_VERSION;
                ctx.Flags = POWER_REQUEST_CONTEXT_SIMPLE_STRING;
                ctx.SimpleReasonString = "SleepTimer: 定时关机倒计时期间保持系统唤醒";

                IntPtr h = PowerCreateRequest(ref ctx);
                bool invalid = (h == IntPtr.Zero || h == new IntPtr(-1));
                if (!invalid)
                {
                    _handle = h;
                    _hasExecution = PowerSetRequest(_handle, POWER_REQUEST_TYPE.PowerRequestExecutionRequired);
                    _hasSystem = PowerSetRequest(_handle, POWER_REQUEST_TYPE.PowerRequestSystemRequired);
                    if (keepDisplayOn)
                    {
                        _hasDisplay = PowerSetRequest(_handle, POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
                    }
                }

                uint flags = ES_CONTINUOUS | ES_SYSTEM_REQUIRED;
                if (keepDisplayOn)
                {
                    flags |= ES_DISPLAY_REQUIRED;
                }
                uint prev = SetThreadExecutionState(flags);

                _keepDisplayOn = keepDisplayOn;
                _isActive = _hasExecution || _hasSystem || _hasDisplay || (prev != 0);
                return _isActive;
            }
        }

        public void Heartbeat()
        {
            lock (_sync)
            {
                if (!_isActive) return;

                uint flags = ES_CONTINUOUS | ES_SYSTEM_REQUIRED;
                if (_keepDisplayOn)
                {
                    flags |= ES_DISPLAY_REQUIRED;
                }
                SetThreadExecutionState(flags);
            }
        }

        public void Release()
        {
            lock (_sync)
            {
                ReleaseInternal();
            }
        }

        private void ReleaseInternal()
        {
            if (_handle != IntPtr.Zero)
            {
                if (_hasDisplay)
                {
                    PowerClearRequest(_handle, POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
                    _hasDisplay = false;
                }
                if (_hasSystem)
                {
                    PowerClearRequest(_handle, POWER_REQUEST_TYPE.PowerRequestSystemRequired);
                    _hasSystem = false;
                }
                if (_hasExecution)
                {
                    PowerClearRequest(_handle, POWER_REQUEST_TYPE.PowerRequestExecutionRequired);
                    _hasExecution = false;
                }
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }

            SetThreadExecutionState(ES_CONTINUOUS);
            _isActive = false;
            _keepDisplayOn = false;
        }

        public void Dispose()
        {
            Release();
        }
    }
}
