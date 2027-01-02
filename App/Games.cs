using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using StandbyCore;

namespace StandbyApp
{
    // Which games run: programs in the Steam libraries, the folders of other stores and the user's own folders, and programs the
    // user named. It asks Windows for a program's path only and never opens a game for reading (anti-cheat).
    public class Games : IStandbyGames
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageNameW(IntPtr h, int flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);
        const uint QueryLimited = 0x1000;

        // Not games, although they are in a game library, and not demanding.
        static readonly string[] NotGames = { "steamwebhelper", "wallpaper32", "wallpaper64", "webwallpaper32", "wallpaperservice32", "ui32", "UnityCrashHandler64", "UnityCrashHandler32", "CrashReportClient" };

        // Replaced as a whole, so other threads always see one complete scan.
        class State { public List<string> Paths = new List<string>(), Names = new List<string>(); public bool Missing; }
        volatile State _now = new State();
        volatile List<string> _roots = new List<string>(), _folders = new List<string>();
        volatile HashSet<string> _names = new HashSet<string>(), _ignored = new HashSet<string>();
        // Path by process id, with the name, because Windows uses ids again. Only Scan touches it.
        readonly Dictionary<int, KeyValuePair<string, string>> _seen = new Dictionary<int, KeyValuePair<string, string>>();

        public bool Running { get { return _now.Names.Count > 0; } }
        public IList<string> Paths { get { return _now.Paths; } }
        public bool PathMissing { get { return _now.Missing; } }
        public IEnumerable<string> Folders { get { return _folders; } }
        public string Names { get { return string.Join(", ", _now.Names); } }

        // Asked from the background. A program the user named as a game can still be demanding, also when it is called like an installer.
        public bool Ignored(string exe)
        {
            string name = BusyRules.NameOf(exe);
            return _ignored.Contains(name) || (!_names.Contains(name) && (NotGames.Contains(name, StringComparer.OrdinalIgnoreCase) || NotDemanding.Installer(name)));
        }

        // Reads the Steam libraries again too, so call it now and then.
        public void Configure(AppSettings s)
        {
            var folders = s.GameFolders.Where(f => Regex.IsMatch(f, @"^[A-Za-z]:\\[^\\]")).ToList();
            var roots = new List<string>(folders);
            foreach (var d in Drives())
                foreach (var f in new[] { @"XboxGames", @"Epic Games", @"GOG Games", @"Program Files\Epic Games", @"Program Files (x86)\GOG Galaxy\Games", @"Program Files\ModifiableWindowsApps" })
                    if (Directory.Exists(d + f)) roots.Add(d + f);
            roots.AddRange(SteamLibraries());
            _roots = roots.Select(r => r.TrimEnd('\\') + "\\").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            _names = new HashSet<string>(s.GameNames, StringComparer.OrdinalIgnoreCase);
            _ignored = new HashSet<string>(s.IgnoredNames, StringComparer.OrdinalIgnoreCase);
            _folders = folders;
        }

        static IEnumerable<string> Drives()
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                bool ok;
                try { ok = d.DriveType == DriveType.Fixed && d.IsReady; } catch { ok = false; }
                if (ok) yield return d.Name;
            }
        }

        static List<string> SteamLibraries()
        {
            var list = new List<string>();
            try
            {
                string steam = null;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam")) if (k != null) steam = k.GetValue("InstallPath") as string;
                if (string.IsNullOrEmpty(steam)) steam = @"C:\Program Files (x86)\Steam";
                var libs = new List<string> { steam };
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                foreach (var l in libs) list.Add(Path.Combine(l, "steamapps", "common"));
            }
            catch (Exception ex) { Log.Warn("Steam libraries not readable: " + ex.Message); }
            return list;
        }

        public void Scan()
        {
            var roots = _roots;
            var names = _names;
            var ignored = _ignored;
            var s = new State();
            var alive = new HashSet<int>();
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    int id = p.Id;
                    string name;
                    try { name = p.ProcessName; } catch { continue; }
                    alive.Add(id);
                    if (ignored.Contains(name)) continue;
                    bool named = names.Contains(name);
                    if (!named && NotGames.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                    KeyValuePair<string, string> known;
                    if (!_seen.TryGetValue(id, out known) || known.Key != name)
                    {
                        known = new KeyValuePair<string, string>(name, PathOf(id));
                        // A path Windows did not give is asked for again at the next scan.
                        if (known.Value.Length > 0) _seen[id] = known; else _seen.Remove(id);
                    }
                    string path = known.Value;
                    if (!named && !roots.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase))) continue;
                    if (!s.Names.Contains(name)) s.Names.Add(name);
                    if (path.Length == 0) s.Missing = true;
                    else if (!s.Paths.Contains(path)) s.Paths.Add(path);
                }
            foreach (var id in _seen.Keys.Where(k => !alive.Contains(k)).ToList()) _seen.Remove(id);
            _now = s;
        }

        static string PathOf(int pid)
        {
            IntPtr h = OpenProcess(QueryLimited, false, pid);
            if (h == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageNameW(h, 0, sb, ref size) ? sb.ToString() : "";
            }
            finally { CloseHandle(h); }
        }
    }
}
