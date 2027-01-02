using System;
using System.Linq;

namespace StandbyApp
{
    // Programs that work hard but leave nothing worth a clean-up: installers, updaters and stores. The same list as RogControl's
    // installations (Models/AppSettings.cs there). Pure, so Tests/NotDemandingTests.cs can run it.
    public static class NotDemanding
    {
        // * at the start or end: any text.
        static readonly string[] Installers =
        {
            "msiexec", "TiWorker", "TrustedInstaller", "MoUsoCoreWorker", "DismHost", "winget", "WindowsPackageManagerServer",
            "setup*", "*setup", "*-setup*", "*_setup*", "*installer*", "install", "unins*", "vc_redist*", "dotnet-*",
            "*updater*", "SteamService",
            // Inno Setup (*.tmp) and NSIS (Au_, Un_A) run under these names; the rest are runtimes that games install.
            "*.tmp", "Au_", "Un_A", "vcredist*", "*prereq*", "dotNetFx*", "oalinst",
            "steam", "EpicGamesLauncher", "Battle.net", "GalaxyClient"
        };

        // name: without .exe
        public static bool Installer(string name) { return Installers.Any(p => Matches(p, name)); }

        static bool Matches(string pattern, string name)
        {
            bool head = pattern.StartsWith('*'), tail = pattern.EndsWith('*');
            string core = pattern.Trim('*');
            if (head && tail) return name.Contains(core, StringComparison.OrdinalIgnoreCase);
            if (tail) return name.StartsWith(core, StringComparison.OrdinalIgnoreCase);
            if (head) return name.EndsWith(core, StringComparison.OrdinalIgnoreCase);
            return string.Equals(core, name, StringComparison.OrdinalIgnoreCase);
        }
    }
}
