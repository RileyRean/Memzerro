using System;
using System.Threading;
using StandbyCore;

namespace StandbyApp
{
    // Runs the shared rules (StandbyCore in External/RogControl) every few seconds.
    public class Cleaner
    {
        const int EveryMs = 5000, FoldersEvery = 60;
        public volatile AppSettings Settings;
        public readonly Games Games = new Games();
        readonly Activity _activity = new Activity();
        readonly object _gate = new object();
        Timer _timer;
        int _ticks;

        public Cleaner(AppSettings s)
        {
            Settings = s;
            StandbyLog.Info = Log.Info;
            StandbyLog.Warn = Log.Warn;
        }

        public void Start() { _timer = new Timer(_ => Tick(), null, 0, EveryMs); }

        public void Changed(AppSettings s)
        {
            Settings = s;
            // The next tick reads the folders again.
            Interlocked.Exchange(ref _ticks, 0);
        }

        void Tick()
        {
            // A slow tick is not joined by the next one.
            if (!Monitor.TryEnter(_gate)) return;
            try
            {
                Look();
                _activity.Measure();
                StandbyMemory.Tick(Settings, Games, Activity.IdleSeconds(), _activity.Busy, false);
            }
            catch (Exception ex) { Log.Warn("Tick: " + ex); }
            finally { Monitor.Exit(_gate); }
        }

        void Look()
        {
            if ((Interlocked.Increment(ref _ticks) - 1) % FoldersEvery == 0) Games.Configure(Settings);
            Games.Scan();
        }

        // Takes a moment, so not the UI thread. Looks for games first: one may have started a second ago.
        public void CleanNow(string why)
        {
            lock (_gate) Look();
            StandbyMemory.CleanNow(Games, why, false, Settings);
        }
    }
}
