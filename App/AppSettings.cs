using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using StandbyCore;

namespace StandbyApp
{
    public class AppSettings : IStandbySettings
    {
        // On at first, as in RogControl: it only removes files of the game or demanding program that was closed.
        public bool StandbyClosedGame { get; set; } = true;
        public int StandbyAfterGameMinutes { get; set; } = 2;
        public bool StandbyIdle { get; set; }
        public int StandbyIdleMinutes { get; set; } = 10;
        public bool StandbyInGame { get; set; }
        public int StandbyLeastMb { get; set; } = 1024;
        public int StandbyFreeBelowMb { get; set; } = 1024;
        // Windows' own files are left alone, unless the user wants them cleaned too: then only while no game runs, after these
        // minutes without input.
        public bool StandbyWindowsToo { get; set; }
        public int StandbyWindowsMinutes { get; set; } = 60;
        // As in RogControl, without the cleaner's third choice 'with everything else'. Not public properties, so they are not saved.
        int IStandbySettings.StandbyWindows { get { return StandbyWindowsToo ? StandbyWindowsFiles.OwnTime : StandbyWindowsFiles.Never; } set { } }
        bool IStandbySettings.StandbyDemanding { get { return true; } }
        public bool GameDetectionEnabled { get { return true; } }
        // Folders with one game per subfolder, besides Steam and the usual store folders.
        public List<string> GameFolders { get; set; } = new List<string>();
        // Program names (without .exe) that are games wherever they are.
        public List<string> GameNames { get; set; } = new List<string>();
        // Program names (without .exe) that never count as a game or as demanding.
        public List<string> IgnoredNames { get; set; } = new List<string>();

        static string FilePath { get { return Path.Combine(DataFolder.Path, "settings.json"); } }

        public void Normalize()
        {
            StandbyLimits.Apply(this);
            GameFolders = Clean(GameFolders);
            GameNames = Names(GameNames);
            IgnoredNames = Names(IgnoredNames);
        }

        static List<string> Names(List<string> l) { return Clean(l).Select(n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - 4) : n).ToList(); }

        static List<string> Clean(List<string> l)
        {
            return (l ?? new List<string>()).Select(x => (x ?? "").Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static AppSettings Load()
        {
            AppSettings s = null;
            try { if (DataFolder.Path != null && File.Exists(FilePath)) s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)); }
            catch (Exception ex) { Log.Warn("Settings not readable, defaults used: " + ex.Message); }
            s = s ?? new AppSettings();
            s.Normalize();
            return s;
        }

        public bool Save()
        {
            if (DataFolder.Path == null) return false;
            try
            {
                string tmp = FilePath + ".new";
                File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, FilePath, true);
                return true;
            }
            catch (Exception ex) { Log.Warn("Settings not saved: " + ex.Message); return false; }
        }
    }
}
