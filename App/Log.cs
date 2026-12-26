using System;
using System.IO;

namespace StandbyApp
{
    // log.txt in the data folder; the one before it is kept as log.old.txt.
    public static class Log
    {
        const long Most = 1000000;
        static readonly object Gate = new object();
        public static string FilePath { get { return DataFolder.Path == null ? null : Path.Combine(DataFolder.Path, "log.txt"); } }

        public static void Info(string m) { Write("INFO", m); }
        public static void Warn(string m) { Write("WARN", m); }

        static void Write(string level, string m)
        {
            string file = FilePath;
            if (file == null) return;
            lock (Gate)
                try
                {
                    var f = new FileInfo(file);
                    if (f.Exists && f.Length > Most) File.Move(file, Path.Combine(DataFolder.Path, "log.old.txt"), true);
                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + m + Environment.NewLine);
                }
                catch { }
        }
    }
}
