using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;

namespace StandbyApp
{
    // Start with Windows: a logon task, because the app needs administrator rights and must not ask at every logon.
    // Only from Program Files: elsewhere any program could replace the file that the task starts with these rights. The task starts
    // the small stub (Autostart/autostart.c), which removes .NET variables from the user's environment first.
    public static class Autostart
    {
        public const string Argument = "--tray";
        static string Stub { get { return Path.Combine(AppContext.BaseDirectory, App.Name + ".Autostart.exe"); } }

        // Why it is not possible, or null.
        public static string Problem()
        {
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\";
            return AppContext.BaseDirectory.StartsWith(programs, StringComparison.OrdinalIgnoreCase) && File.Exists(Stub) ? null
                : "Start with Windows needs the installed version (" + App.Name + "-Setup.exe).";
        }

        public static bool IsOn() { return Run("/Query", "/TN", App.Name) == 0; }

        public static bool Set(bool on)
        {
            if (!on) return Run("/Delete", "/TN", App.Name, "/F") == 0;
            if (Problem() != null || DataFolder.Path == null) return false;
            string xml = "<?xml version='1.0' encoding='UTF-16'?><Task version='1.2' xmlns='http://schemas.microsoft.com/windows/2004/02/mit/task'>"
                + "<Triggers><LogonTrigger><Enabled>true</Enabled></LogonTrigger></Triggers>"
                + "<Principals><Principal id='Author'><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
                + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
                + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Enabled>true</Enabled></Settings>"
                + "<Actions Context='Author'><Exec><Command>" + SecurityElement.Escape(Stub) + "</Command><Arguments>" + Argument + "</Arguments></Exec></Actions></Task>";
            // In the data folder, which only administrators can write.
            string file = Path.Combine(DataFolder.Path, "task.xml");
            try
            {
                File.WriteAllText(file, xml, Encoding.Unicode);
                return Run("/Create", "/TN", App.Name, "/XML", file, "/F") == 0;
            }
            catch (Exception ex) { Log.Warn("Start with Windows: " + ex.Message); return false; }
            finally { try { File.Delete(file); } catch { } }
        }

        static int Run(params string[] args)
        {
            try
            {
                var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe")) { CreateNoWindow = true, UseShellExecute = false };
                foreach (var a in args) info.ArgumentList.Add(a);
                using (var p = Process.Start(info)) return p.WaitForExit(15000) ? p.ExitCode : -1;
            }
            catch (Exception ex) { Log.Warn("schtasks: " + ex.Message); return -1; }
        }
    }
}
