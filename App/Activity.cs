using System;
using System.Runtime.InteropServices;

namespace StandbyApp
{
    // Is somebody using the PC, or is it working?
    public class Activity
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint Size, Time; }
        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        // Busy full screen, Direct3D full screen or presenting.
        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int state);
        [DllImport("kernel32.dll")]
        static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        // A game controller is no input for Windows and a game in a window is not full screen, but either keeps the processor busy.
        const double BusyCpu = 0.25;
        long _idle, _total;
        bool _cpuBusy = true;

        public static double IdleSeconds()
        {
            var i = new LASTINPUTINFO { Size = 8 };
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Time) / 1000.0 : 0;
        }

        // The processor's load since the last call; the first one counts as busy.
        public void Measure()
        {
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) { _cpuBusy = true; return; }
            // Kernel time contains the idle time.
            long total = kernel + user, span = total - _total;
            _cpuBusy = _total == 0 || span <= 0 || 1 - (idle - _idle) / (double)span >= BusyCpu;
            _idle = idle; _total = total;
        }

        public bool Busy()
        {
            int state;
            return _cpuBusy || SHQueryUserNotificationState(out state) == 0 && state >= 2 && state <= 4;
        }
    }
}
